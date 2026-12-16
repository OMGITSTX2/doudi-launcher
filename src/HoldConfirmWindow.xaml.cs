using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using DoudiLauncher.Services;

namespace DoudiLauncher;

/// <summary>
/// A safer confirmation for actions that remove or reset data. The player holds the button
/// until it fills; letting go early drains the fill back and cancels the action.
/// </summary>
public partial class HoldConfirmWindow : Window
{
    private const double HoldSeconds = 1.15;
    private const double DrainSeconds = 0.45;

    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private bool _holding;
    private bool _completed;
    private double _progress;
    private DateTime _lastTick;

    public HoldConfirmWindow(string title, string message, string holdText = "Hold to remove")
    {
        InitializeComponent();
        Title = title;
        TitleText.Text = title;
        MessageText.Text = message;
        HoldLabel.Text = holdText;
        _timer.Tick += Timer_Tick;
        Closed += (_, _) => _timer.Stop();
        Loaded += (_, _) =>
        {
            UpdateFill();
            HoldButton.Focus();
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DarkTitleBar.Apply(this);
    }

    private void BeginHold()
    {
        if (_completed) return;
        _holding = true;
        _lastTick = DateTime.UtcNow;
        if (!_timer.IsEnabled) _timer.Start();
    }

    private void StopHold()
    {
        _holding = false;
        if (HoldButton.IsMouseCaptured) HoldButton.ReleaseMouseCapture();
    }

    private void EnsureDrain()
    {
        if (_progress > 0 && !_timer.IsEnabled)
        {
            _lastTick = DateTime.UtcNow;
            _timer.Start();
        }
    }

    private void HoldButton_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        BeginHold();
        HoldButton.CaptureMouse();
        e.Handled = true;
    }

    private void HoldButton_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        StopHold();
        EnsureDrain();
        e.Handled = true;
    }

    private void HoldButton_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Space && e.Key != Key.Enter) return;
        if (!e.IsRepeat && !_holding) BeginHold();
        e.Handled = true;
    }

    private void HoldButton_PreviewKeyUp(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Space && e.Key != Key.Enter) return;
        StopHold();
        EnsureDrain();
        e.Handled = true;
    }

    private void HoldButton_LostMouseCapture(object sender, MouseEventArgs e)
    {
        if (_holding) StopHold();
    }

    private void HoldButton_MouseLeave(object sender, MouseEventArgs e)
    {
        if (_holding) StopHold();
    }

    private void Window_Deactivated(object? sender, EventArgs e)
    {
        if (_holding) StopHold();
    }

    private void Window_Closing(object? sender, CancelEventArgs e) => _timer.Stop();

    private void Timer_Tick(object? sender, EventArgs e)
    {
        var now = DateTime.UtcNow;
        var dt = Math.Clamp((now - _lastTick).TotalSeconds, 0, 0.1);
        _lastTick = now;

        _progress = _holding
            ? Math.Min(1, _progress + dt / HoldSeconds)
            : Math.Max(0, _progress - dt / DrainSeconds);

        UpdateFill();

        if (_progress >= 1 && _holding)
        {
            _completed = true;
            _holding = false;
            _timer.Stop();
            if (HoldButton.IsMouseCaptured) HoldButton.ReleaseMouseCapture();
            DialogResult = true;
            return;
        }

        if (!_holding && _progress <= 0) _timer.Stop();
    }

    private void UpdateFill()
    {
        if (HoldFill is null) return;
        var width = HoldButton.ActualWidth > 0 ? HoldButton.ActualWidth : HoldButton.Width;
        HoldFill.Width = Math.Max(0, width * _progress);
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
