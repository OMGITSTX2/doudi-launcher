using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using DoudiLauncher.Models;
using DoudiLauncher.Services;
using Microsoft.Win32;

namespace DoudiLauncher;

public partial class AddPortWindow : Window
{
    private readonly List<PortEntry> _ports;
    private readonly string _root;
    private bool _busy;
    private bool _closing;

    /// <summary>The new port, when the link installed one.</summary>
    public PortEntry? Added { get; private set; }

    /// <summary>The installed port whose text changed, when the user chose to update only that.</summary>
    public PortEntry? DescriptionUpdated { get; private set; }

    public AddPortWindow(IEnumerable<PortEntry> ports, string root)
    {
        InitializeComponent();
        _ports = ports.ToList();
        _root = root;
        UpdateAddButtonState();
        Loaded += (_, _) => LinkBox.Focus();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DarkTitleBar.Apply(this);
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        _closing = true;
        base.OnClosing(e);
    }

    private void LinkBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_busy && StatusText is not null)
        {
            // A new link clears an old error so the status text matches what is in the box now.
            if (StatusText.Text.StartsWith("Paste a GitHub link", StringComparison.Ordinal) ||
                StatusText.Text.StartsWith("Did not work.", StringComparison.Ordinal))
            {
                Status("Press Add port to install from this link, or choose From a zip file.");
            }
        }
        UpdateAddButtonState();
    }

    /// <summary>Add port needs a GitHub link, and a tooltip explains the disabled state.</summary>
    private void UpdateAddButtonState()
    {
        if (AddButton is null || LinkBox is null) return;
        var hasLink = LinkBox.Text.Trim().Length > 0;
        AddButton.IsEnabled = !_busy && hasLink;
        AddButton.ToolTip = _busy
            ? "Wait for the port work to finish."
            : hasLink ? "Install the port from this GitHub link." : "Paste a GitHub link first.";
    }

    private void Status(string text)
    {
        StatusText.Text = text;

        if (text.StartsWith("Downloading", StringComparison.OrdinalIgnoreCase))
        {
            var match = Regex.Match(text, @"(\d+)\s*%");
            if (match.Success && int.TryParse(match.Groups[1].Value, out var percent))
                SetProgress(0.38 + Math.Clamp(percent, 0, 100) * 0.0044);
        }
        else if (text.StartsWith("Downloaded", StringComparison.OrdinalIgnoreCase))
        {
            SetProgress(0.82);
        }
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        UpdateAddButtonState();
        ZipButton.IsEnabled = !busy;
        LinkBox.IsEnabled = !busy;
        Mouse.OverrideCursor = busy ? Cursors.Wait : null;
        AddButton.Cursor = busy ? Cursors.Arrow : Cursors.Hand;
        AddButtonLabel.Text = busy ? "Working..." : "Add port";

        if (busy) SetProgress(0.04);
        else DrainProgress();
    }

    /// <summary>The Add port button becomes a progress bar while the repo and release are fetched.</summary>
    private void SetProgress(double value)
    {
        if (ProgressFill is null) return;

        value = Math.Clamp(value, 0, 1);
        var width = AddButton.ActualWidth > 0 ? AddButton.ActualWidth : 140;
        var from = double.IsNaN(ProgressFill.Width) ? 0 : ProgressFill.Width;
        var to = width * value;

        ProgressFill.BeginAnimation(FrameworkElement.WidthProperty, null);
        ProgressFill.Width = to;
        if (Math.Abs(to - from) < 0.5) return;

        var animation = new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(180))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.Stop,
        };
        ProgressFill.BeginAnimation(FrameworkElement.WidthProperty, animation);
    }

    private void DrainProgress()
    {
        if (ProgressFill is null) return;

        var from = double.IsNaN(ProgressFill.Width) ? 0 : ProgressFill.Width;
        ProgressFill.BeginAnimation(FrameworkElement.WidthProperty, null);
        ProgressFill.Width = 0;
        if (from <= 0.5) return;

        var animation = new DoubleAnimation(from, 0, TimeSpan.FromMilliseconds(200))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.Stop,
        };
        ProgressFill.BeginAnimation(FrameworkElement.WidthProperty, animation);
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        DialogResult = false;
    }

    private async void Add_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;

        var link = RepoLink.Parse(LinkBox.Text);
        if (link is null)
        {
            Status("Paste a GitHub link, like https://github.com/owner/repo");
            return;
        }

        SetBusy(true);
        var tempDir = Path.Combine(Path.GetTempPath(), "doudi-port-" + Guid.NewGuid().ToString("N"));

        try
        {
            Status("Reading " + link.Slug + " on GitHub...");
            SetProgress(0.08);
            var repo = await GitHubClient.GetRepoAsync(link);

            Status("Reading the latest release...");
            SetProgress(0.18);
            var release = await GitHubClient.GetLatestReleaseAsync(link);

            Status("Reading the README...");
            SetProgress(0.26);
            string? readme = null;
            try
            {
                readme = await GitHubClient.GetReadmeAsync(link);
            }
            catch (Exception)
            {
                // The README is a nice-to-have. A failure here must not stop the add.
            }

            Status("Checking PortWatch VI...");
            SetProgress(0.34);
            var watch = await PortWatch.FindAsync(link);

            var description = PortDescription.Build(repo, release, watch, readme);
            var version = release?.Tag ?? "";

            if (description.Length > 0)
            {
                Status(description);
                SetProgress(0.38);
            }

            var existing = PortMatch.Find(_ports, link);
            if (existing is not null)
            {
                var answer = MessageBox.Show(this,
                    existing.Name + " is already installed in:\n" + existing.Folder +
                    "\n\nDo you want to update only its description?\n\n" +
                    "Yes: update the description.\n" +
                    "No: download the latest release into a new folder.",
                    "Port already installed", MessageBoxButton.YesNo, MessageBoxImage.Question);

                if (answer == MessageBoxResult.Yes)
                {
                    existing.Description = description;
                    existing.SourceUrl = repo.HtmlUrl;
                    if (version.Length > 0) existing.Version = version;

                    DescriptionUpdated = existing;
                    DialogResult = true;
                    return;
                }
            }

            if (release is null)
                throw new InvalidOperationException("This repo has no releases. Use From a zip file instead.");

            var asset = GitHubClient.PickDownload(release)
                        ?? throw new InvalidOperationException(
                            "The latest release has no zip or exe file. Use From a zip file instead.");

            Directory.CreateDirectory(tempDir);
            var file = Path.Combine(tempDir, Path.GetFileName(asset.Name));
            await GitHubClient.DownloadAsync(asset, file, new Progress<string>(Status));
            if (_closing) return;

            Status("Installing " + asset.Name + "...");
            SetProgress(0.9);

            var isZip = asset.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);
            var port = isZip ? PortImporter.Import(file, _root) : PortImporter.ImportFile(file, link.Repo, _root);

            port.SourceUrl = repo.HtmlUrl;
            port.Version = version;
            port.Description = description;

            TryDelete(file);

            Added = port;
            SetProgress(1);
            DialogResult = true;
        }
        catch (Exception ex)
        {
            if (!_closing) Status("Did not work. " + ex.Message + "\n\nCheck the GitHub link and your internet connection, then try again.");
        }
        finally
        {
            TryDeleteDirectory(tempDir);
            if (!_closing) SetBusy(false);
        }
    }

    private void Zip_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;

        var dialog = new OpenFileDialog
        {
            Title = "Add a port from a zip file",
            Filter = "Zip files (*.zip)|*.zip|All files (*.*)|*.*",
        };

        if (dialog.ShowDialog(this) != true) return;

        try
        {
            Added = PortImporter.Import(dialog.FileName, _root);
            DialogResult = true;
        }
        catch (Exception ex)
        {
            Status("Could not install the port. " + ex.Message + "\n\nCheck that the zip file is still in your Downloads folder and that the port folder is writable, then try again.");
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch (Exception)
        {
            // A leftover file in the temp folder does not matter.
        }
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path)) Directory.Delete(path, recursive: true);
        }
        catch (Exception)
        {
            // A leftover folder in the temp folder does not matter.
        }
    }
}
