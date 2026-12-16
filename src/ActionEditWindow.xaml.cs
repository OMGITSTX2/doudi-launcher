using System.Windows;
using DoudiLauncher.Models;
using DoudiLauncher.Services;
using Microsoft.Win32;

namespace DoudiLauncher;

public partial class ActionEditWindow : Window
{
    private readonly GameActionEntry _action;
    private readonly bool _isNew;

    /// <summary>The action after the user presses Save.</summary>
    public GameActionEntry Result => _action;

    public ActionEditWindow(GameActionEntry? action = null)
    {
        InitializeComponent();

        _isNew = action is null;
        _action = action is null ? new GameActionEntry() : Clone(action);

        TitleText.Text = _isNew ? "Add action" : "Edit action";
        NameBox.Text = _action.Name;
        PathBox.Text = _action.Path;
        ArgsBox.Text = _action.Arguments;
        WorkBox.Text = _action.WorkingDirectory;
        AdminBox.IsChecked = _action.RunAsAdmin;

        TypeBox.SelectedIndex = _action.Type switch
        {
            "URL" => 1,
            "Script" => 2,
            _ => 0,
        };

        Loaded += (_, _) =>
        {
            NameBox.Focus();
            UpdateTypeFields();
        };
    }

    private void TypeBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!IsInitialized) return;
        UpdateTypeFields();
    }

    private void UpdateTypeFields()
    {
        if (PathLabel is null || BrowseButton is null) return;
        var type = (TypeBox.SelectedItem as System.Windows.Controls.ComboBoxItem)?.Content as string ?? "Program";
        PathLabel.Text = type switch
        {
            "URL" => "Link (https://...)",
            "Script" => "PowerShell text or script file",
            _ => "Program or file",
        };
        BrowseButton.Visibility = type == "URL" ? Visibility.Collapsed : Visibility.Visible;
        PathBox.ToolTip = type == "URL"
            ? "Example: https://example.com"
            : type == "Script"
                ? "PowerShell text, or the path of a .ps1 or .bat file"
                : "Path of the program or file";
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DarkTitleBar.Apply(this);
    }

    private static GameActionEntry Clone(GameActionEntry a) => new()
    {
        Id = a.Id,
        Type = a.Type,
        Name = a.Name,
        Path = a.Path,
        Arguments = a.Arguments,
        WorkingDirectory = a.WorkingDirectory,
        RunAsAdmin = a.RunAsAdmin,
    };

    private void BrowsePath_Click(object sender, RoutedEventArgs e)
    {
        var type = (TypeBox.SelectedItem as System.Windows.Controls.ComboBoxItem)?.Content as string ?? "Program";

        if (type == "Script")
        {
            var dialog = new OpenFileDialog
            {
                Title = "Pick a script",
                Filter = "Scripts (*.ps1;*.bat;*.cmd)|*.ps1;*.bat;*.cmd|Programs (*.exe)|*.exe|All files (*.*)|*.*",
            };
            if (dialog.ShowDialog(this) == true) PathBox.Text = dialog.FileName;
            return;
        }

        if (type == "URL")
        {
            PathBox.Focus();
            return;
        }

        var exeDialog = new OpenFileDialog
        {
            Title = "Pick a program",
            Filter = "Programs (*.exe;*.bat;*.cmd)|*.exe;*.bat;*.cmd|All files (*.*)|*.*",
        };
        if (exeDialog.ShowDialog(this) == true) PathBox.Text = exeDialog.FileName;
    }

    private void BrowseWork_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Pick the working folder" };
        if (dialog.ShowDialog(this) == true) WorkBox.Text = dialog.FolderName;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var name = NameBox.Text.Trim();
        if (name.Length == 0)
        {
            MessageBox.Show(this, "Give the action a name.", "Action", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var type = (TypeBox.SelectedItem as System.Windows.Controls.ComboBoxItem)?.Content as string ?? "Program";
        var path = PathBox.Text.Trim();

        if (path.Length == 0 && type != "Script")
        {
            MessageBox.Show(this, "Pick a file or type a URL.", "Action", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        _action.Name = name;
        _action.Type = type;
        _action.Path = path;
        _action.Arguments = ArgsBox.Text.Trim();
        _action.WorkingDirectory = WorkBox.Text.Trim();
        _action.RunAsAdmin = AdminBox.IsChecked == true;
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
