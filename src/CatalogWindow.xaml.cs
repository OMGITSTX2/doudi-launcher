using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using DoudiLauncher.Models;
using DoudiLauncher.Services;

namespace DoudiLauncher;

public partial class CatalogWindow : Window
{
    private readonly List<GameEntry> _existing;
    private readonly AppSettings _settings;
    private bool _busy;
    private bool _closing;
    private CancellationTokenSource? _searchCts;
    private CancellationTokenSource? _addCts;
    private string _searchProvider = "Steam Store";

    /// <summary>The new tracker game, when the user pressed Add to library.</summary>
    public GameEntry? Added { get; private set; }

    public CatalogWindow(IEnumerable<GameEntry> existing, AppSettings settings)
    {
        InitializeComponent();
        _existing = existing.ToList();
        _settings = settings;

        ProviderBox.ItemsSource = new[] { "Steam Store", "IGDB" };
        ProviderBox.SelectedIndex = 0;
        UpdateStates();

        Loaded += (_, _) => SearchBox.Focus();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DarkTitleBar.Apply(this);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        _closing = true;
        _searchCts?.Cancel();
        _addCts?.Cancel();
        base.OnClosing(e);
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        ProviderBox.IsEnabled = !busy;
        SearchBox.IsEnabled = !busy;
        UpdateStates();
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => UpdateStates();

    private void UpdateStates()
    {
        if (SearchButton is null || SearchBox is null || AddButton is null) return;

        var hasName = SearchBox.Text.Trim().Length > 0;
        SearchButton.IsEnabled = !_busy && hasName;
        SearchButton.ToolTip = _busy
            ? "Wait for the current search to finish."
            : hasName ? "Search the online catalog." : "Type a game name first.";

        var hasResult = ResultsList.SelectedItem is MetadataResult;
        AddButton.IsEnabled = !_busy && hasResult;
        AddButton.ToolTip = _busy
            ? "Wait for the current search to finish."
            : hasResult
                ? "Add this game to your library to track it."
                : "Pick a search result first, then Add to library.";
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
            StatusText.Text = "Type a game name first, then press Search.";
            return;
        }

        var provider = ProviderBox.SelectedItem as string ?? "Steam Store";
        _searchProvider = provider;

        SetBusy(true);
        StatusText.Text = "Searching " + provider + "...";
        ResultsList.ItemsSource = null;
        UpdateStates();

        var cts = new CancellationTokenSource();
        _searchCts = cts;

        try
        {
            var results = await MetadataService.SearchAsync(provider, query, _settings, cts.Token);
            if (_closing) return;

            ResultsList.ItemsSource = results;
            if (results.Count > 0)
            {
                ResultsList.SelectedIndex = 0;
                StatusText.Text = results.Count + " result(s). Pick the right one, then Add to library.";
            }
            else
            {
                StatusText.Text = "No results. Try a shorter name or the other source.";
            }
        }
        catch (OperationCanceledException)
        {
            // The window closed while the search was running.
        }
        catch (Exception ex)
        {
            if (!_closing) StatusText.Text = "Search failed. Check your internet connection and try again. Details: " + ex.Message;
        }
        finally
        {
            if (ReferenceEquals(_searchCts, cts)) _searchCts = null;
            cts.Dispose();
            if (!_closing)
            {
                SetBusy(false);
                UpdateStates();
            }
        }
    }

    /// <summary>Stops old results from another source from being added after the source changes.</summary>
    private void ProviderBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _busy || ResultsList is null) return;
        var provider = ProviderBox.SelectedItem as string;
        if (string.IsNullOrWhiteSpace(provider)) return;

        ResultsList.ItemsSource = null;
        UpdateStates();
        StatusText.Text = "Source changed to " + provider + ". Press Search to load results from " + provider + ".";
    }

    private void ResultsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateStates();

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
            ? "Add this game to get the full text and pictures."
            : result.Description;
        SelectedDescription.Text = description.Length > 1200 ? description[..1200] + "..." : description;
    }

    private async void Add_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        if (ResultsList.SelectedItem is not MetadataResult selected)
        {
            StatusText.Text = "Pick a search result from the list first, then press Add to library.";
            return;
        }

        SetBusy(true);
        StatusText.Text = "Getting the details of " + selected.Name + "...";
        var cts = new CancellationTokenSource();
        _addCts = cts;

        try
        {
            var details = await MetadataService.GetDetailsAsync(_searchProvider, selected, _settings, cts.Token);
            if (_closing) return;
            if (details is null)
            {
                StatusText.Text = "The service did not return details for this game. Pick another result or source.";
                return;
            }

            StatusText.Text = "Saving the game and its pictures...";
            var game = CatalogService.CreateEntry(CatalogService.UniqueId(_existing, details.Name), details);

            if (DownloadArtBox.IsChecked == true)
                await MetadataService.ApplyAsync(game, details, downloadArt: true, cts.Token);
            if (_closing) return;

            Added = game;
            StatusText.Text = "Added " + game.Name + ".";
            DialogResult = true;
        }
        catch (OperationCanceledException)
        {
            // The window closed while the details or pictures were loading.
        }
        catch (Exception ex)
        {
            if (!_closing) StatusText.Text = "Add failed. Check your internet connection and that the data folder is writable. Details: " + ex.Message;
        }
        finally
        {
            if (ReferenceEquals(_addCts, cts)) _addCts = null;
            cts.Dispose();
            if (!_closing && IsLoaded)
            {
                SetBusy(false);
                UpdateStates();
            }
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
