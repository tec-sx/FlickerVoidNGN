using System;
using System.ComponentModel;
using System.Globalization;

namespace Straylight.Kits.Interface.Hud;

/// <summary>
/// A speedometer for the HUD (Views/Hud/SpeedView.xaml), in <see cref="HudPartType.BottomRight"/> while the player drives: the speed
/// and how far round its dial it is, the lamps, the indicators, the hand brake, a stalled engine and how sound the vehicle is. The
/// game hands it its vehicle's reading each frame; words are made only as what they say changes.
/// </summary>
public sealed class SpeedModel : Model
{
    private static readonly PropertyChangedEventArgs SpeedChanged = new PropertyChangedEventArgs(nameof(Speed));
    private static readonly PropertyChangedEventArgs ShareChanged = new PropertyChangedEventArgs(nameof(Share));
    private static readonly PropertyChangedEventArgs ReversingChanged = new PropertyChangedEventArgs(nameof(IsReversing));
    private static readonly PropertyChangedEventArgs LitChanged = new PropertyChangedEventArgs(nameof(IsLit));
    private static readonly PropertyChangedEventArgs LeftChanged = new PropertyChangedEventArgs(nameof(IsLeftOn));
    private static readonly PropertyChangedEventArgs RightChanged = new PropertyChangedEventArgs(nameof(IsRightOn));
    private static readonly PropertyChangedEventArgs BrakeChanged = new PropertyChangedEventArgs(nameof(IsHandBrakeOn));
    private static readonly PropertyChangedEventArgs StalledChanged = new PropertyChangedEventArgs(nameof(IsStalled));
    private static readonly PropertyChangedEventArgs ConditionChanged = new PropertyChangedEventArgs(nameof(Condition));

    private readonly float _most;
    private int _shown;
    private string _speed = "0";
    private float _share;
    private bool _isReversing;
    private bool _isLit;
    private bool _isLeftOn;
    private bool _isRightOn;
    private bool _isHandBrakeOn;
    private bool _isStalled;
    private float _condition = 1;

    /// <param name="most">The speed its bar is full at, in the unit it is told in.</param>
    public SpeedModel(float most)
    {
        _most = most;
    }

    /// <summary>In whole kilometres an hour.</summary>
    public string Speed
    {
        get
        {
            return _speed;
        }
    }

    public float Share
    {
        get
        {
            return _share;
        }
    }

    public bool IsReversing
    {
        get
        {
            return _isReversing;
        }
    }

    public bool IsLit
    {
        get
        {
            return _isLit;
        }
    }

    public bool IsLeftOn
    {
        get
        {
            return _isLeftOn;
        }
    }

    public bool IsRightOn
    {
        get
        {
            return _isRightOn;
        }
    }

    public bool IsHandBrakeOn
    {
        get
        {
            return _isHandBrakeOn;
        }
    }

    public bool IsStalled
    {
        get
        {
            return _isStalled;
        }
    }

    /// <summary>From 1, sound, to 0, wrecked.</summary>
    public float Condition
    {
        get
        {
            return _condition;
        }
    }

    public void ShowSpeed(float speed, bool isReversing)
    {
        int whole = (int)MathF.Round(speed);
        if (whole != _shown)
        {
            _shown = whole;
            Set(ref _speed, whole.ToString(CultureInfo.InvariantCulture), SpeedChanged);
            Set(ref _share, Math.Clamp(whole / _most, 0, 1), ShareChanged);
        }

        Set(ref _isReversing, isReversing, ReversingChanged);
    }

    public void ShowLamps(bool isLit, bool isLeftOn, bool isRightOn)
    {
        Set(ref _isLit, isLit, LitChanged);
        Set(ref _isLeftOn, isLeftOn, LeftChanged);
        Set(ref _isRightOn, isRightOn, RightChanged);
    }

    public void ShowState(bool isHandBrakeOn, bool isStalled, float condition)
    {
        Set(ref _isHandBrakeOn, isHandBrakeOn, BrakeChanged);
        Set(ref _isStalled, isStalled, StalledChanged);
        Set(ref _condition, condition, ConditionChanged);
    }
}
