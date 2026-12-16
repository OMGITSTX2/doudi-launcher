namespace DoudiLauncher.Services;

/// <summary>The move or button action from one Xbox controller poll.</summary>
public readonly record struct ControllerFrame(bool MoveLeft, bool MoveRight, bool Launch, bool Back, bool Favorite)
{
    public static readonly ControllerFrame None = new(false, false, false, false, false);
}

/// <summary>Maps the buttons and stick of an Xbox controller to the fullscreen view.</summary>
public sealed class ControllerInput
{
    public const ushort PadUp = 0x0001;
    public const ushort PadDown = 0x0002;
    public const ushort PadLeft = 0x0004;
    public const ushort PadRight = 0x0008;
    public const ushort PadA = 0x1000;
    public const ushort PadB = 0x2000;
    public const ushort PadY = 0x8000;

    public const short StickDeadZone = 20000;
    public const int RepeatMilliseconds = 350;

    private bool _lastLeft;
    private bool _lastRight;
    private ushort _lastButtons;
    private DateTime _nextRepeat = DateTime.MinValue;

    /// <summary>
    /// Reads one poll. Left/Right, Up/Down and the left stick move the single row.
    /// A or Enter starts, B closes, Y changes Favorite. Held directions repeat after a delay.
    /// </summary>
    public ControllerFrame Read(ushort buttons, short thumbLX, short thumbLY, DateTime now)
    {
        var left = (buttons & PadLeft) != 0 || (buttons & PadUp) != 0 ||
                   thumbLX < -StickDeadZone || thumbLY > StickDeadZone;
        var right = (buttons & PadRight) != 0 || (buttons & PadDown) != 0 ||
                    thumbLX > StickDeadZone || thumbLY < -StickDeadZone;

        var moveLeft = false;
        var moveRight = false;
        var leftPressed = left && !_lastLeft;
        var rightPressed = right && !_lastRight;

        if (left && (leftPressed || now >= _nextRepeat))
        {
            moveLeft = true;
            _nextRepeat = now.AddMilliseconds(RepeatMilliseconds);
        }
        else if (right && (rightPressed || now >= _nextRepeat))
        {
            moveRight = true;
            _nextRepeat = now.AddMilliseconds(RepeatMilliseconds);
        }

        var launch = (buttons & PadA) != 0 && (_lastButtons & PadA) == 0;
        var back = (buttons & PadB) != 0 && (_lastButtons & PadB) == 0;
        var favorite = (buttons & PadY) != 0 && (_lastButtons & PadY) == 0;

        _lastButtons = buttons;
        _lastLeft = left;
        _lastRight = right;

        return new ControllerFrame(moveLeft, moveRight, launch, back, favorite);
    }

    /// <summary>Forgets held buttons after the controller disconnects or the view closes.</summary>
    public void Reset()
    {
        _lastButtons = 0;
        _lastLeft = false;
        _lastRight = false;
        _nextRepeat = DateTime.MinValue;
    }
}
