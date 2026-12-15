using System.IO;
using System.Windows;
using System.Windows.Input;
using DoudiLauncher.Models;
using DoudiLauncher.Services;
using Microsoft.Win32;

namespace DoudiLauncher;

public partial class AddPortWindow : Window
{
    private readonly List<PortEntry> _ports;
    private readonly string _root;
    private bool _busy;

    /// <summary>The new port, when the link installed one.</summary>
    public PortEntry? Added { get; private set; }

    /// <summary>The installed port whose text changed, when the user chose to update only that.</summary>
    public PortEntry? DescriptionUpdated { get; private set; }

    public AddPortWindow(IEnumerable<PortEntry> ports, string root)
    {
        InitializeComponent();
        _ports = ports.ToList();
        _root = root;
        Loaded += (_, _) => LinkBox.Focus();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DarkTitleBar.Apply(this);
    }

    private void Status(string text) => StatusText.Text = text;

    private void SetBusy(bool busy)
    {
        _busy = busy;
        AddButton.IsEnabled = !busy;
        ZipButton.IsEnabled = !busy;
        LinkBox.IsEnabled = !busy;
        Mouse.OverrideCursor = busy ? Cursors.Wait : null;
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

        try
        {
            Status("Reading " + link.Slug + " on GitHub...");
            var repo = await GitHubClient.GetRepoAsync(link);

            Status("Reading the latest release...");
            var release = await GitHubClient.GetLatestReleaseAsync(link);

            Status("Reading the README...");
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
            var watch = await PortWatch.FindAsync(link);

            var description = PortDescription.Build(repo, release, watch, readme);
            var version = release?.Tag ?? "";

            if (description.Length > 0) Status(description);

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

            var file = Path.Combine(Path.GetTempPath(), asset.Name);
            await GitHubClient.DownloadAsync(asset, file, new Progress<string>(Status));

            Status("Installing " + asset.Name + "...");

            var isZip = asset.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);
            var port = isZip ? PortImporter.Import(file, _root) : PortImporter.ImportFile(file, link.Repo, _root);

            port.SourceUrl = repo.HtmlUrl;
            port.Version = version;
            port.Description = description;

            TryDelete(file);

            Added = port;
            DialogResult = true;
        }
        catch (Exception ex)
        {
            Status("Failed. " + ex.Message);
        }
        finally
        {
            SetBusy(false);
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
            Status("Failed. " + ex.Message);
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
}
