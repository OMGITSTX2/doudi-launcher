using System.ComponentModel;
using System.IO;
using System.Windows;
using DoudiLauncher.Services;

namespace DoudiLauncher;

public partial class UpdateWindow : Window
{
    private UpdateInfo? _info;
    private bool _busy;
    private bool _closing;
    private CancellationTokenSource? _cts;

    public UpdateWindow()
    {
        InitializeComponent();
        VersionText.Text = "This build: Doudi Launcher " + BackupService.BuildVersion() +
                           "  ·  Updates come from the public GitHub releases. Your library and settings stay untouched.";
        Loaded += async (_, _) => await CheckAsync();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DarkTitleBar.Apply(this);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        _closing = true;
        _cts?.Cancel();
        base.OnClosing(e);
    }

    private async void Check_Click(object sender, RoutedEventArgs e) => await CheckAsync();

    private async Task CheckAsync()
    {
        if (_busy) return;
        SetBusy(true);
        StatusText.Text = "Checking GitHub for the latest release...";
        HeadlineText.Text = "Checking for updates...";
        DetailText.Text = "";
        NotesBox.Text = "";
        DownloadButton.IsEnabled = false;
        PageButton.IsEnabled = false;

        var cts = new CancellationTokenSource();
        _cts = cts;
        try
        {
            var info = await UpdateService.CheckAsync(cts.Token);
            if (_closing) return;

            _info = info;
            if (info is null)
            {
                HeadlineText.Text = "Could not check for updates";
                DetailText.Text = "GitHub did not answer. Check your internet connection, then press Check again.";
                StatusText.Text = "";
                return;
            }

            NotesBox.Text = string.IsNullOrWhiteSpace(info.Notes) ? "No release notes." : info.Notes.Trim();
            PageButton.IsEnabled = true;
            PageButton.ToolTip = "Open the release page in your web browser.";

            if (info.IsNewer)
            {
                HeadlineText.Text = "Version " + info.Tag + " is available";
                DetailText.Text = "This build is " + BackupService.BuildVersion() +
                                  (info.PublishedAt is not null ? "  ·  published " + info.PublishedAt.Value.LocalDateTime.ToString("d MMM yyyy") : "") +
                                  (info.Asset is not null ? "  ·  " + info.Asset.Name + " (" + DisplayText.Size(info.Asset.Size) + ")" : "") +
                                  ". Download it, close the launcher, then replace your old DoudiLauncher.exe with the new file. Your data folder stays the same.";
                DownloadButton.IsEnabled = info.Asset is not null;
                DownloadButton.ToolTip = info.Asset is not null ? "Download " + info.Asset.Name : "This release has no exe file. Open the release page.";
                StatusText.Text = "New version found: " + info.Tag + ".";
            }
            else
            {
                HeadlineText.Text = "You have the latest version";
                DetailText.Text = "The newest public release is " + info.Tag + " and this build is " + BackupService.BuildVersion() + ".";
                StatusText.Text = "";
            }
        }
        catch (OperationCanceledException)
        {
            // The window closed.
        }
        catch (Exception ex)
        {
            if (!_closing)
            {
                HeadlineText.Text = "Could not check for updates";
                DetailText.Text = "Details: " + ex.Message;
            }
        }
        finally
        {
            if (ReferenceEquals(_cts, cts)) _cts = null;
            cts.Dispose();
            if (!_closing)
            {
                SetBusy(false);
                if (_info is not null && _info.IsNewer && _info.Asset is not null) DownloadButton.IsEnabled = true;
            }
        }
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        CheckButton.IsEnabled = !busy;
    }

    private async void Download_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || _info is null || _info.Asset is null) return;

        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        if (!Directory.Exists(folder)) folder = Path.GetTempPath();
        var target = Path.Combine(folder, "DoudiLauncher-" + _info.Tag.TrimStart('v', 'V') + ".exe");

        if (File.Exists(target))
        {
            var answer = MessageBox.Show(this,
                "A file with this name already exists:\n\n" + target + "\n\nDownload it again and replace the file?",
                "Download update", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) return;
        }

        SetBusy(true);
        DownloadButton.IsEnabled = false;
        PageButton.IsEnabled = false;
        DownloadProgress.Visibility = Visibility.Visible;
        StatusText.Text = "Starting the download...";

        var cts = new CancellationTokenSource();
        _cts = cts;
        try
        {
            var asset = _info.Asset;
            var progress = new Progress<string>(text => { if (!_closing) StatusText.Text = text; });
            await GitHubClient.DownloadAsync(asset, target, progress, cts.Token);
            if (_closing) return;

            StatusText.Text = "Downloaded to " + target;
            DetailText.Text = "The new version is saved in your Downloads folder. Close Doudi Launcher, replace the old DoudiLauncher.exe with this file, then start it again. Your data folder and library stay the same.";
            var open = MessageBox.Show(this,
                "The new version was saved to:\n\n" + target + "\n\nOpen the folder now?",
                "Download complete", MessageBoxButton.YesNo, MessageBoxImage.Information);
            if (open == MessageBoxResult.Yes) SystemTools.OpenFolder(folder);
        }
        catch (OperationCanceledException)
        {
            // The window closed.
        }
        catch (Exception ex)
        {
            if (!_closing)
            {
                StatusText.Text = "The download failed. Check your internet connection and free disk space, then try again. Details: " + ex.Message;
                try { if (File.Exists(target)) File.Delete(target); } catch (Exception) { }
            }
        }
        finally
        {
            if (ReferenceEquals(_cts, cts)) _cts = null;
            cts.Dispose();
            if (!_closing)
            {
                SetBusy(false);
                DownloadProgress.Visibility = Visibility.Collapsed;
                if (_info is not null && _info.Asset is not null) DownloadButton.IsEnabled = true;
                if (_info is not null) PageButton.IsEnabled = true;
            }
        }
    }

    private void Page_Click(object sender, RoutedEventArgs e)
    {
        if (_info is not null) SystemTools.OpenUrl(_info.ReleaseUrl);
    }

    private void Close_Click(object sender, RoutedEventArgs e) => DialogResult = _info?.IsNewer == true;
}
