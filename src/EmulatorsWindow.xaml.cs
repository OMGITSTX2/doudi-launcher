using System.Windows;
using System.Windows.Controls;
using DoudiLauncher.Models;
using DoudiLauncher.Services;
using Microsoft.Win32;

namespace DoudiLauncher;

public partial class EmulatorsWindow : Window
{
    private readonly List<EmulatorEntry> _emulators;
    private int _selectedIndex = -1;
    private bool _loading;

    public EmulatorsWindow()
    {
        InitializeComponent();
        _emulators = Store.LoadEmulators().Select(Clone).ToList();
        RefreshList(0);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DarkTitleBar.Apply(this);
    }

    private static EmulatorEntry Clone(EmulatorEntry e) => new()
    {
        Id = e.Id,
        Name = e.Name,
        Executable = e.Executable,
        Arguments = e.Arguments,
        Platforms = e.Platforms,
        BuiltIn = e.BuiltIn,
    };

    private static string RowText(EmulatorEntry e) => e.Name + (e.BuiltIn ? "" : "  (custom)");

    private void RefreshList(int select)
    {
        _loading = true;
        EmulatorsList.ItemsSource = _emulators.Select(RowText).ToList();
        if (_emulators.Count > 0)
        {
            select = Math.Clamp(select, 0, _emulators.Count - 1);
            EmulatorsList.SelectedIndex = select;
            _selectedIndex = select;
            LoadFields(_emulators[select]);
        }
        else
        {
            _selectedIndex = -1;
            NameBox.Text = "";
            PlatformsBox.Text = "";
            ExeBox.Text = "";
            ArgsBox.Text = "";
        }

        _loading = false;
        UpdateRemoveState();
        UpdateSaveState();
    }

    private void NameBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_loading) UpdateSaveState();
    }

    /// <summary>Save waits for a name on every emulator, and a visible hint says what to fix.</summary>
    private void UpdateSaveState()
    {
        if (SaveButton is null || SaveHintText is null || NameBox is null) return;
        for (var i = 0; i < _emulators.Count; i++)
        {
            var name = (i == _selectedIndex ? NameBox.Text : _emulators[i].Name) ?? "";
            if (name.Trim().Length == 0)
            {
                SaveButton.IsEnabled = false;
                SaveButton.ToolTip = "Every emulator needs a name. Type a name for each emulator.";
                SaveHintText.Visibility = Visibility.Visible;
                return;
            }
        }

        SaveButton.IsEnabled = true;
        SaveButton.ToolTip = "Save the emulator list.";
        SaveHintText.Visibility = Visibility.Collapsed;
    }

    /// <summary>Remove needs a selected emulator, and the tooltip says so while it is disabled.</summary>
    private void UpdateRemoveState()
    {
        if (RemoveButton is null) return;
        RemoveButton.IsEnabled = _selectedIndex >= 0 && _selectedIndex < _emulators.Count;
        RemoveButton.ToolTip = RemoveButton.IsEnabled
            ? "Remove the selected emulator from the list. Game files are not touched."
            : "Pick an emulator first, then Remove.";
    }

    private void RefreshTexts()
    {
        var selected = EmulatorsList.SelectedIndex;
        _loading = true;
        EmulatorsList.ItemsSource = _emulators.Select(RowText).ToList();
        EmulatorsList.SelectedIndex = selected;
        _loading = false;
        UpdateRemoveState();
    }

    private void LoadFields(EmulatorEntry e)
    {
        NameBox.Text = e.Name;
        PlatformsBox.Text = e.Platforms;
        ExeBox.Text = e.Executable;
        ArgsBox.Text = e.Arguments;
    }

    private void SaveFields()
    {
        if (_selectedIndex < 0 || _selectedIndex >= _emulators.Count) return;
        var e = _emulators[_selectedIndex];
        e.Name = NameBox.Text.Trim();
        e.Platforms = PlatformsBox.Text.Trim();
        e.Executable = ExeBox.Text.Trim();
        e.Arguments = ArgsBox.Text.Trim();
    }

    private void EmulatorsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        var next = EmulatorsList.SelectedIndex;
        if (next < 0 || next == _selectedIndex) return;

        SaveFields();
        _selectedIndex = next;
        LoadFields(_emulators[next]);
        RefreshTexts();
        UpdateRemoveState();
    }

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        SaveFields();

        _emulators.Add(new EmulatorEntry
        {
            Id = "custom-" + Guid.NewGuid().ToString("N")[..8],
            Name = "New emulator",
            Arguments = "\"{ImagePath}\"",
            BuiltIn = false,
        });

        RefreshList(_emulators.Count - 1);
        NameBox.Focus();
        NameBox.SelectAll();
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedIndex < 0 || _selectedIndex >= _emulators.Count) return;

        var name = _emulators[_selectedIndex].Name;
        var dialog = new HoldConfirmWindow(
            "Remove emulator",
            "Remove " + name + " from the emulator list?",
            "Hold to remove") { Owner = this };
        if (dialog.ShowDialog() != true) return;

        _emulators.RemoveAt(_selectedIndex);
        RefreshList(Math.Min(_selectedIndex, _emulators.Count - 1));
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Pick the emulator exe",
            Filter = "Programs (*.exe;*.bat;*.cmd)|*.exe;*.bat;*.cmd|All files (*.*)|*.*",
        };

        if (dialog.ShowDialog(this) == true) ExeBox.Text = dialog.FileName;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        SaveFields();

        if (_emulators.Any(x => string.IsNullOrWhiteSpace(x.Name)))
        {
            MessageBox.Show(this, "Every emulator needs a name. Select the emulator with an empty name, type a name, then press Save emulators.", "Emulators", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        // Ids become unique again in case a user-made profile was copied by hand.
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var emulator in _emulators)
        {
            if (string.IsNullOrWhiteSpace(emulator.Id) || !used.Add(emulator.Id))
            {
                emulator.Id = "custom-" + Guid.NewGuid().ToString("N")[..8];
                used.Add(emulator.Id);
            }
        }

        Store.SaveEmulators(_emulators);
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
