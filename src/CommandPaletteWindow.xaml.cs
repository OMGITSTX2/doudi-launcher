using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DoudiLauncher.Models;
using DoudiLauncher.Services;

namespace DoudiLauncher;

public partial class CommandPaletteWindow : Window
{
    private readonly List<GameEntry> _games;
    private readonly bool _hasSelection;
    private readonly ObservableCollection<Row> _rows = new();

    public GameEntry? SelectedGame { get; private set; }
    public string CommandId { get; private set; } = "";
    public bool SelectOnly { get; private set; }

    public CommandPaletteWindow(IEnumerable<GameEntry> games, bool hasSelectedGame)
    {
        InitializeComponent();
        _games = games.ToList();
        _hasSelection = hasSelectedGame;
        ResultsList.ItemsSource = _rows;

        QueryBox.TextChanged += (_, _) => Refresh();
        Loaded += (_, _) =>
        {
            QueryBox.Focus();
            Refresh();
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DarkTitleBar.Apply(this);
    }

    private void Refresh()
    {
        QueryHint.Visibility = QueryBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;

        var results = CommandSearch.Search(QueryBox.Text, _games, _hasSelection);
        _rows.Clear();
        foreach (var result in results) _rows.Add(new Row(result));

        if (_rows.Count > 0) ResultsList.SelectedIndex = 0;
        EmptyText.Visibility = _rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        CountText.Text = _rows.Count == 1 ? "1 result" : _rows.Count + " results";
    }

    private void Move(int delta)
    {
        if (_rows.Count == 0) return;
        var index = Math.Clamp(ResultsList.SelectedIndex + delta, 0, _rows.Count - 1);
        ResultsList.SelectedIndex = index;
        ResultsList.ScrollIntoView(ResultsList.SelectedItem);
    }

    private void Choose(Row? row)
    {
        if (row is null) return;

        if (row.Game is not null)
        {
            SelectedGame = row.Game;
            SelectOnly = (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift;
        }
        else
        {
            CommandId = row.CommandId;
        }

        DialogResult = true;
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            DialogResult = false;
            e.Handled = true;
        }
        else if (e.Key == Key.Down)
        {
            Move(1);
            e.Handled = true;
        }
        else if (e.Key == Key.Up)
        {
            Move(-1);
            e.Handled = true;
        }
        else if (e.Key == Key.Enter)
        {
            Choose(ResultsList.SelectedItem as Row);
            e.Handled = true;
        }
    }

    private void ResultsList_MouseDoubleClick(object sender, MouseButtonEventArgs e) =>
        Choose(ResultsList.SelectedItem as Row);

    public sealed class Row
    {
        private readonly PaletteResult _result;

        public Row(PaletteResult result) => _result = result;

        public GameEntry? Game => _result.Game;
        public string CommandId => _result.CommandId;
        public string Title => _result.Title;
        public string Subtitle => _result.Subtitle;
        public string Badge => _result.Kind == "Game" ? "GAME" : "COMMAND";
        public override string ToString() => Badge + "  " + Title;
    }
}
