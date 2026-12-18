using System.Windows;
using DoudiLauncher.Models;
using DoudiLauncher.Services;
using Microsoft.Win32;

namespace DoudiLauncher;

public partial class ProfileEditWindow : Window
{
    private readonly LaunchProfileEntry _profile;
    private readonly bool _isNew;

    /// <summary>The profile after the user presses Save.</summary>
    public LaunchProfileEntry Result => _profile;

    public ProfileEditWindow(LaunchProfileEntry? profile = null)
    {
        InitializeComponent();

        _isNew = profile is null;
        _profile = profile is null ? new LaunchProfileEntry() : Clone(profile);

        TitleText.Text = _isNew ? "Add launch profile" : "Edit launch profile";
        NameBox.Text = _profile.Name;
        ArgsBox.Text = _profile.Arguments;
        WorkBox.Text = _profile.WorkingDirectory;
        AdminBox.IsChecked = _profile.RunAsAdmin;

        Loaded += (_, _) => NameBox.Focus();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DarkTitleBar.Apply(this);
    }

    private static LaunchProfileEntry Clone(LaunchProfileEntry p) => new()
    {
        Id = string.IsNullOrWhiteSpace(p.Id) ? Guid.NewGuid().ToString("N") : p.Id,
        Name = p.Name,
        Arguments = p.Arguments,
        WorkingDirectory = p.WorkingDirectory,
        RunAsAdmin = p.RunAsAdmin,
    };

    private void BrowseWork_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Pick the working folder" };
        if (Directory.Exists(WorkBox.Text)) dialog.InitialDirectory = WorkBox.Text;
        if (dialog.ShowDialog(this) == true) WorkBox.Text = dialog.FolderName;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var name = NameBox.Text.Trim();
        if (name.Length == 0)
        {
            MessageBox.Show(this, "Type a profile name, for example Windowed 1080p, then press Save.", "Launch profile",
                MessageBoxButton.OK, MessageBoxImage.Information);
            NameBox.Focus();
            return;
        }

        _profile.Name = name;
        _profile.Arguments = ArgsBox.Text.Trim();
        _profile.WorkingDirectory = WorkBox.Text.Trim();
        _profile.RunAsAdmin = AdminBox.IsChecked == true;
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
