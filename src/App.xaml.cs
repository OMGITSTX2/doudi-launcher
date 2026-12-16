using System.IO;
using System.Windows;
using DoudiLauncher.Services;

namespace DoudiLauncher;

public partial class App : Application
{
    private Mutex? _mutex;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += (_, args) =>
        {
            Log(args.Exception);
            args.Handled = true;
        };

        AppDomain.CurrentDomain.UnhandledException += (_, args) => Log(args.ExceptionObject as Exception);

        // The window is simple and mostly still. Software drawing always paints, also on a
        // PC whose graphics driver shows a white window.
        System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;

        Log("start");

        // One copy at a time keeps games.json and settings.json in one piece.
        var created = true;
        try
        {
            _mutex = new Mutex(initiallyOwned: true, "DoudiLauncher_SingleInstance", out created);
        }
        catch (Exception ex)
        {
            Log(ex, "single instance check failed");
        }

        if (!created)
        {
            MessageBox.Show("Doudi Launcher is already open.\n\nUse the window or the icon in the notification area.",
                "Doudi Launcher", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        try
        {
            var settings = Store.LoadSettings();
            ThemeService.Apply(settings.Theme);
        }
        catch (Exception ex)
        {
            Log(ex, "theme start failed");
        }

        var window = new MainWindow();
        MainWindow = window;
        window.Show();
        window.ApplyStartupArgs(e.Args);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            _mutex?.ReleaseMutex();
        }
        catch (Exception)
        {
            // The mutex may not be owned if start-up stopped early.
        }

        _mutex?.Dispose();
        base.OnExit(e);
    }

    /// <summary>Writes a line to Launcher\data\app.log. It helps when the window stays empty.</summary>
    public static void Log(string text) => Log(null, text);

    public static void Log(Exception? error, string? text = null)
    {
        try
        {
            Directory.CreateDirectory(AppPaths.DataDir);

            var line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + (text ?? "") +
                       (error is null ? "" : " " + error);

            File.AppendAllText(Path.Combine(AppPaths.DataDir, "app.log"), line + Environment.NewLine);
        }
        catch (Exception)
        {
            // A log that cannot be written must not stop the app.
        }
    }
}
