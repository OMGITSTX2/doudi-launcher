using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using DoudiLauncher.Models;
using DoudiLauncher.Services;

namespace DoudiLauncher;

public partial class MetadataWindow : Window
{
    private readonly GameEntry _game;
    private readonly AppSettings _settings;
    private bool _busy;
    private bool _closing;
    private bool _skeletonVisible;
    private CancellationTokenSource? _applyCts;
    private CancellationTokenSource? _searchCts;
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
        UpdateSearchState();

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
        _searchCts?.Cancel();
        base.OnClosing(e);
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        UpdateSearchState();
        UpdateApplyState();
        ProviderBox.IsEnabled = !busy;
        SearchBox.IsEnabled = !busy;
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => UpdateSearchState();

    /// <summary>Search needs a game name, and its tooltip says what is missing while disabled.</summary>
    private void UpdateSearchState()
    {
        if (SearchButton is null || SearchBox is null) return;
        var hasName = SearchBox.Text.Trim().Length > 0;
        SearchButton.IsEnabled = !_busy && hasName;
        SearchButton.ToolTip = _busy
            ? "Wait for the current search to finish."
            : hasName ? "Search for this game." : "Type a game name first.";
    }

    /// <summary>Enables Apply only with a selected result, and tells the user what to do when it is disabled.</summary>
    private void UpdateApplyState()
    {
        var hasResult = ResultsList.SelectedItem is MetadataResult;
        ApplyButton.IsEnabled = !_busy && hasResult;
        ApplyButton.ToolTip = _busy
            ? "Wait for the current search to finish."
            : hasResult
                ? "Copy this result into the game."
                : "Pick a search result first, then Apply to game.";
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
        ShowSearchSkeleton();
        ResultsList.ItemsSource = null;
        ApplyButton.IsEnabled = false;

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
                StatusText.Text = results.Count + " result(s). Pick the right one, then Apply.";
            }
            else
            {
                StatusText.Text = "No results. Try a shorter name or the other provider.";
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
                HideSearchSkeleton();
            }
        }
    }

    /// <summary>Shows a shimmer placeholder while the network search runs, then fades it away to reveal the results.</summary>
    private void ShowSearchSkeleton()
    {
        _skeletonVisible = true;
        SkeletonOverlay.BeginAnimation(OpacityProperty, null);
        ResultsList.BeginAnimation(OpacityProperty, null);
        DetailCard.BeginAnimation(OpacityProperty, null);
        SkeletonOverlay.Visibility = Visibility.Visible;
        SkeletonOverlay.Opacity = 1;
        ResultsList.Opacity = 0;
        DetailCard.Opacity = 0;

        var shine = SkeletonShine.RenderTransform as TranslateTransform;
        if (shine is null)
        {
            shine = new TranslateTransform();
            SkeletonShine.RenderTransform = shine;
        }

        shine.BeginAnimation(TranslateTransform.XProperty, null);
        var width = ResultsGrid.ActualWidth > 0 ? ResultsGrid.ActualWidth : 860;
        var sweep = new DoubleAnimation(-260, width + 260, TimeSpan.FromSeconds(1.15))
        {
            RepeatBehavior = RepeatBehavior.Forever,
        };
        shine.BeginAnimation(TranslateTransform.XProperty, sweep);
    }

    private void HideSearchSkeleton()
    {
        if (!_skeletonVisible) return;
        _skeletonVisible = false;

        var shine = SkeletonShine.RenderTransform as TranslateTransform;
        shine?.BeginAnimation(TranslateTransform.XProperty, null);

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var duration = TimeSpan.FromMilliseconds(220);
        var fadeOut = new DoubleAnimation(1, 0, duration) { EasingFunction = ease };
        var fadeIn = new DoubleAnimation(0, 1, duration) { EasingFunction = ease };
        fadeOut.Completed += (_, _) =>
        {
            if (_skeletonVisible || _closing) return;
            SkeletonOverlay.BeginAnimation(OpacityProperty, null);
            SkeletonOverlay.Opacity = 1;
            SkeletonOverlay.Visibility = Visibility.Collapsed;
            ResultsList.BeginAnimation(OpacityProperty, null);
            ResultsList.Opacity = 1;
            DetailCard.BeginAnimation(OpacityProperty, null);
            DetailCard.Opacity = 1;
        };

        SkeletonOverlay.BeginAnimation(OpacityProperty, fadeOut);
        ResultsList.BeginAnimation(OpacityProperty, fadeIn);
        DetailCard.BeginAnimation(OpacityProperty, fadeIn);
    }

    /// <summary>Stops old results from another source from being applied after the source changes.</summary>
    private void ProviderBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _busy || ResultsList is null) return;
        var provider = ProviderBox.SelectedItem as string;
        if (string.IsNullOrWhiteSpace(provider)) return;

        ResultsList.ItemsSource = null;
        UpdateApplyState();
        StatusText.Text = "Source changed to " + provider + ". Press Search to load results from " + provider + ".";
    }

    private void ResultsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateApplyState();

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
            StatusText.Text = "Pick a search result from the list first, then press Apply to game.";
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
            if (!_closing) StatusText.Text = "Apply failed. Check that the data folder is writable, then try again. Details: " + ex.Message;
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
