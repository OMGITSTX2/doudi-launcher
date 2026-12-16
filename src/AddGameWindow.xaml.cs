using System.IO;
using System.Windows;
using DoudiLauncher.Models;
using DoudiLauncher.Services;
using Microsoft.Win32;

namespace DoudiLauncher;

public partial class AddGameWindow : Window
{
    private readonly List<GameEntry> _existing;
    private string _artPath = "";

    /// <summary>The games the dialog made.</summary>
    public List<GameEntry> Added { get; } = new();

    public AddGameWindow(IEnumerable<GameEntry> existing)
    {
        InitializeComponent();
        _existing = existing.ToList();
        Loaded += (_, _) => FolderBox.Focus();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DarkTitleBar.Apply(this);
    }

    private void Status(string text) => StatusText.Text = text;

    private void BrowseFolder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Pick the game folder" };
        if (dialog.ShowDialog(this) != true) return;

        UseFolder(dialog.FolderName);
    }

    private void UseFolder(string folder)
    {
        folder = DisplayText.NormalizeFolder(folder);
        FolderBox.Text = folder;

        var name = Path.GetFileName(folder);
        if (NameBox.Text.Trim().Length == 0) NameBox.Text = name;

        Status("Folder picked. You pick the game exe the first time you press Play. The ports already in this folder show after you add the game.");
    }

    private void ChooseArt_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Pick a picture for this game",
            Filter = "Pictures (*.jpg;*.jpeg;*.png;*.webp)|*.jpg;*.jpeg;*.png;*.webp|All files (*.*)|*.*",
        };

        if (dialog.ShowDialog(this) != true) return;

        try
        {
            var id = MakeId(NameBox.Text.Trim().Length > 0 ? NameBox.Text : Path.GetFileName(FolderBox.Text));
            Directory.CreateDirectory(AppPaths.ArtDir);

            var extension = Path.GetExtension(dialog.FileName);
            var target = Path.Combine(AppPaths.ArtDir,
                id + "-chosen-" + Guid.NewGuid().ToString("N")[..6] + extension);

            File.Copy(dialog.FileName, target, overwrite: true);
            _artPath = target;

            Status("Picture saved in the launcher data folder: " + Path.GetFileName(target));
        }
        catch (Exception ex)
        {
            Status("The picture could not be saved. " + ex.Message);
        }
    }

    private void ClearArt_Click(object sender, RoutedEventArgs e)
    {
        _artPath = "";
        Status("Picture cleared. The game gets a plain colour.");
    }

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        var folder = DisplayText.NormalizeFolder(FolderBox.Text);
        FolderBox.Text = folder;

        if (!Directory.Exists(folder))
        {
            Status("Pick a game folder first.");
            return;
        }

        var name = NameBox.Text.Trim();
        if (name.Length == 0) name = Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar));
        if (name.Length == 0) name = "Game";

        if (_existing.Any(g => string.Equals(DisplayText.NormalizeFolder(g.Folder), folder, StringComparison.OrdinalIgnoreCase)))
        {
            Status("This folder is already in the list.");
            return;
        }

        Added.Add(new GameEntry
        {
            Id = UniqueId(name),
            Name = name,
            Folder = folder,
            ArtPath = _artPath,
            Added = DateTime.Now,
            CompletionStatus = "Not Played",
            // The exe stays empty: the user picks it on the first Play.
            // The ports that are already in this folder show as cards after the disk scan.
            Ports = PortScanner.SeedFromRoot(folder),
        });

        DialogResult = true;
    }

    private void AddFolderOfGames_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Pick the folder that holds the games" };
        if (dialog.ShowDialog(this) != true) return;

        var found = GameScanner.ScanFolder(dialog.FolderName);

        if (found.Count == 0)
        {
            Status("No game folder was found in that folder.");
            return;
        }

        var skipped = 0;

        foreach (var (foundFolder, name) in found)
        {
            var folder = DisplayText.NormalizeFolder(foundFolder);

            if (_existing.Any(g => string.Equals(DisplayText.NormalizeFolder(g.Folder), folder, StringComparison.OrdinalIgnoreCase)) ||
                Added.Any(g => string.Equals(g.Folder, folder, StringComparison.OrdinalIgnoreCase)))
            {
                skipped++;
                continue;
            }

            Added.Add(new GameEntry
            {
                Id = UniqueId(name),
                Name = name,
                Folder = folder,
                Added = DateTime.Now,
                CompletionStatus = "Not Played",
                Ports = PortScanner.SeedFromRoot(folder),
            });
        }

        if (Added.Count == 0)
        {
            Status("Every game in that folder is already in the list.");
            return;
        }

        Status("Added " + Added.Count + " game(s)." + (skipped > 0 ? " " + skipped + " were already in the list." : ""));
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private string UniqueId(string name)
    {
        var baseId = MakeId(name);
        var id = baseId;
        var number = 2;

        while (_existing.Any(g => g.Id == id) || Added.Any(g => g.Id == id))
        {
            id = baseId + "-" + number;
            number++;
        }

        return id;
    }

    private static string MakeId(string name)
    {
        var id = PortScanner.MakeId(name);
        return id.Length == 0 ? "game" : id;
    }
}
