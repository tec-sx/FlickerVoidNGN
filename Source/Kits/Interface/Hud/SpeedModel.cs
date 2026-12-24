using System;
using Straylight.Framework.Elements.Models;

namespace Straylight.Kits.Interface.Hud;

/// <summary>
/// A speedometer for the HUD (Hud/Speed.slview), in <see cref="HudPartType.BottomRight"/> while the player drives: the speed and how
/// far along its bar it is, the lamps, the indicators, the hand brake, a stalled engine and how sound the vehicle is. The game hands it
/// its vehicle's reading each frame.
/// </summary>
public sealed partial class SpeedModel : ViewModel
{
    private readonly float _most;
    private int _speed;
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
    public int Speed
    {
        get
        {
            return _speed;
        }
    }

    /// <summary>How full its bar is, from 0 to 1.</summary>
    public float Share
    {
        get
        {
            return Math.Clamp(_speed / _most, 0, 1);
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
        Set(ref _speed, whole);
        Set(ref _isReversing, isReversing);
    }

    public void ShowLamps(bool isLit, bool isLeftOn, bool isRightOn)
    {
        Set(ref _isLit, isLit);
        Set(ref _isLeftOn, isLeftOn);
        Set(ref _isRightOn, isRightOn);
    }

    public void ShowState(bool isHandBrakeOn, bool isStalled, float condition)
    {
        Set(ref _isHandBrakeOn, isHandBrakeOn);
        Set(ref _isStalled, isStalled);
        Set(ref _condition, condition);
    }
}
