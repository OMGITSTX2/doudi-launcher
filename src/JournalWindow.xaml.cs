using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DoudiLauncher.Models;
using DoudiLauncher.Services;

namespace DoudiLauncher;

/// <summary>Per-game journal: dated notes with an optional spoiler mark and search.</summary>
public partial class JournalWindow : Window
{
    private readonly GameEntry _game;
    private readonly Action _onChanged;
    private readonly HashSet<JournalEntry> _revealed = new();
    private string _query = "";

    public JournalWindow(GameEntry game, Action onChanged)
    {
        InitializeComponent();
        _game = game;
        _onChanged = onChanged;
        Title = "Journal — " + game.Name;
        TitleText.Text = "Journal — " + game.Name;
        Rebuild();
        Loaded += (_, _) => AddBox.Focus();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DarkTitleBar.Apply(this);
    }

    private void Search_Changed(object sender, TextChangedEventArgs e)
    {
        _query = SearchBox.Text;
        if (SearchHint is not null) SearchHint.Visibility = _query.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        Rebuild();
    }

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        var entry = JournalService.Add(_game, AddBox.Text, SpoilerBox.IsChecked == true);
        if (entry is null)
        {
            StatusText.Text = "Write a note first.";
            return;
        }

        AddBox.Text = "";
        SpoilerBox.IsChecked = false;
        StatusText.Text = "Note saved.";
        _onChanged();
        Rebuild();
    }

    private void Rebuild()
    {
        EntriesPanel.Children.Clear();
        var all = _game.Journal ?? new List<JournalEntry>();
        var list = JournalService.Filter(all, _query);
        CountText.Text = all.Count == 0 ? "" : list.Count + " of " + all.Count;

        if (list.Count == 0)
        {
            var empty = new TextBlock
            {
                Text = all.Count == 0 ? "No notes yet. Write the first one above." : "No notes match this search.",
                FontSize = 13,
                Foreground = (Brush)FindResource("Text.Muted"),
                Margin = new Thickness(6, 10, 6, 10),
                TextWrapping = TextWrapping.Wrap,
            };
            EntriesPanel.Children.Add(empty);
            return;
        }

        foreach (var entry in list) EntriesPanel.Children.Add(BuildCard(entry));
    }

    private Border BuildCard(JournalEntry entry)
    {
        var primary = (Brush)FindResource("Text.Primary");
        var muted = (Brush)FindResource("Text.Muted");
        var secondary = (Brush)FindResource("Text.Secondary");

        var panel = new StackPanel();
        var head = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        var date = new TextBlock
        {
            Text = entry.Date.ToString("d MMM yyyy HH:mm"),
            FontSize = 11,
            Foreground = muted,
            VerticalAlignment = VerticalAlignment.Center,
        };
        DockPanel.SetDock(date, Dock.Left);
        head.Children.Add(date);

        var remove = new Button
        {
            Content = "Remove",
            Style = (Style)FindResource("TonalButton"),
            Width = 74,
            Height = 28,
            FontSize = 11,
            HorizontalAlignment = HorizontalAlignment.Right,
            ToolTip = "Delete this note.",
        };
        var current = entry;
        remove.Click += (_, _) =>
        {
            if (JournalService.Delete(_game, current))
            {
                StatusText.Text = "Note removed.";
                _onChanged();
                Rebuild();
            }
        };
        DockPanel.SetDock(remove, Dock.Right);
        head.Children.Add(remove);

        var hidden = entry.Spoiler && !_revealed.Contains(entry);
        if (entry.Spoiler)
        {
            var chip = new Border
            {
                Background = (Brush)FindResource("Accent.Soft"),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(6, 2, 6, 2),
                Margin = new Thickness(8, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = "SPOILER",
                    FontSize = 9,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = primary,
                },
            };
            DockPanel.SetDock(chip, Dock.Left);
            head.Children.Add(chip);
        }

        panel.Children.Add(head);

        if (hidden)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(new TextBlock
            {
                Text = "Spoiler hidden.",
                FontSize = 13,
                Foreground = secondary,
                VerticalAlignment = VerticalAlignment.Center,
            });
            var show = new Button
            {
                Content = "Show",
                Style = (Style)FindResource("TonalButton"),
                Width = 62,
                Height = 28,
                FontSize = 11,
                Margin = new Thickness(10, 0, 0, 0),
                ToolTip = "Show the hidden text of this note.",
            };
            show.Click += (_, _) =>
            {
                _revealed.Add(entry);
                Rebuild();
            };
            row.Children.Add(show);
            panel.Children.Add(row);
        }
        else
        {
            panel.Children.Add(new TextBlock
            {
                Text = entry.Text,
                FontSize = 13,
                Foreground = primary,
                TextWrapping = TextWrapping.Wrap,
            });
            if (entry.Spoiler)
            {
                var hide = new Button
                {
                    Content = "Hide spoiler",
                    Style = (Style)FindResource("TonalButton"),
                    Width = 96,
                    Height = 28,
                    FontSize = 11,
                    Margin = new Thickness(0, 8, 0, 0),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    ToolTip = "Hide the text of this note again.",
                };
                hide.Click += (_, _) =>
                {
                    _revealed.Remove(entry);
                    Rebuild();
                };
                panel.Children.Add(hide);
            }
        }

        return new Border
        {
            Background = (Brush)FindResource("Surface.Elevated"),
            BorderBrush = (Brush)FindResource("Border.Card"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(12, 10, 12, 10),
            Margin = new Thickness(0, 0, 0, 8),
            Child = panel,
        };
    }

    private void Close_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}
