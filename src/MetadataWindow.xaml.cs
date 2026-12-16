using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using DoudiLauncher.Models;
using DoudiLauncher.Services;

namespace DoudiLauncher;

public partial class MetadataWindow : Window
{
    private readonly GameEntry _game;
    private readonly AppSettings _settings;
    private bool _busy;
    private bool _closing;
    private CancellationTokenSource? _applyCts;
    private string _searchProvider = "Steam Store";

    public bool Applied { get; private set; }

    public MetadataWindow(GameEntry game, AppSettings settings)
    {
        InitializeComponent();
        _game = game;
        _settings = settings;

        TitleText.Text = "Download metadata for " + game.Name;
        SearchBox.Text = game.Name;
        ProviderBox.ItemsSource = new[] { "Steam Store", "IGDB" };
        ProviderBox.SelectedIndex = 0;

        Loaded += async (_, _) =>
        {
            SearchBox.Focus();
            await RunSearchAsync();
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DarkTitleBar.Apply(this);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        _closing = true;
        _applyCts?.Cancel();
        base.OnClosing(e);
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        SearchButton.IsEnabled = !busy;
        ApplyButton.IsEnabled = !busy && ResultsList.SelectedItem is MetadataResult;
        ProviderBox.IsEnabled = !busy;
        SearchBox.IsEnabled = !busy;
    }

    private async void Search_Click(object sender, RoutedEventArgs e)
    {
        await RunSearchAsync();
    }

    private async Task RunSearchAsync()
    {
        if (_busy) return;

        var query = SearchBox.Text.Trim();
        if (query.Length == 0)
        {
            StatusText.Text = "Type a name first.";
            return;
        }

        var provider = ProviderBox.SelectedItem as string ?? "Steam Store";
        _searchProvider = provider;

        SetBusy(true);
        StatusText.Text = "Searching " + provider + "...";
        ResultsList.ItemsSource = null;
        ApplyButton.IsEnabled = false;

        try
        {
            var results = await MetadataService.SearchAsync(provider, query, _settings);
            if (_closing) return;

            ResultsList.ItemsSource = results;
            if (results.Count > 0)
            {
                ResultsList.SelectedIndex = 0;
                StatusText.Text = results.Count + " result(s). Pick the right one, then Apply.";
            }
            else
            {
                StatusText.Text = "No results. Try a shorter name or the other provider.";
            }
        }
        catch (Exception ex)
        {
            if (!_closing) StatusText.Text = "Search failed. " + ex.Message;
        }
        finally
        {
            if (!_closing) SetBusy(false);
        }
    }

    private void ResultsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        ApplyButton.IsEnabled = !_busy && ResultsList.SelectedItem is MetadataResult;

        if (ResultsList.SelectedItem is not MetadataResult result)
        {
            SelectedTitle.Text = "Pick a search result";
            SelectedSubtitle.Text = "";
            SelectedDescription.Text = "";
            return;
        }

        SelectedTitle.Text = result.Name;
        SelectedSubtitle.Text = result.Subtitle;
        var description = string.IsNullOrWhiteSpace(result.Description)
            ? "Open this result and press Apply to get the full text and pictures."
            : result.Description;
        SelectedDescription.Text = description.Length > 1200 ? description[..1200] + "..." : description;
    }

    private async void Apply_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        if (ResultsList.SelectedItem is not MetadataResult selected)
        {
            StatusText.Text = "Pick a result first.";
            return;
        }

        SetBusy(true);
        StatusText.Text = "Getting the details of " + selected.Name + "...";
        var cts = new CancellationTokenSource();
        _applyCts = cts;

        try
        {
            var provider = _searchProvider;
            var details = await MetadataService.GetDetailsAsync(provider, selected, _settings, cts.Token);
            if (_closing) return;
            if (details is null)
            {
                StatusText.Text = "The service did not return details for this game. Pick another result or provider.";
                return;
            }

            StatusText.Text = "Saving metadata...";
            var downloaded = await MetadataService.ApplyAsync(_game, details, DownloadArtBox.IsChecked == true, cts.Token);
            if (_closing) return;

            Applied = true;
            StatusText.Text = downloaded ? "Metadata and pictures saved." : "Metadata saved.";
            DialogResult = true;
        }
        catch (OperationCanceledException)
        {
            // The window closed while the details or pictures were loading.
        }
        catch (Exception ex)
        {
            if (!_closing) StatusText.Text = "Apply failed. " + ex.Message;
        }
        finally
        {
            if (ReferenceEquals(_applyCts, cts)) _applyCts = null;
            cts.Dispose();
            if (!_closing && IsLoaded) SetBusy(false);
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
