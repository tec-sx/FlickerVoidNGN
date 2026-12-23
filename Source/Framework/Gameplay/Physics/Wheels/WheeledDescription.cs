using System;
using System.Numerics;

namespace Straylight.Framework.Physics.Wheels;

/// <summary>How a body on wheels pulls, grips and stands. It has one gear: the pull and the top speed are said, not a gearbox.</summary>
public struct WheeledDescription
{
    /// <summary>The engine's most, in newton metres; 0 for a body that is only towed.</summary>
    public float Torque;

    public float IdleRpm;
    public float RedlineRpm;

    /// <summary>In metres a second; the engine reaches its redline a tenth past it.</summary>
    public float TopSpeed;

    /// <summary>How hard the tyres hold ordinary ground, a body of friction 0.5, before they slide, in the pull of the earth.</summary>
    public float Grip;

    /// <summary>The share of it left once they slide.</summary>
    public float SlideGrip;

    /// <summary>What keeps an axle's two wheels level, in newtons for each metre one stands higher than the other: 5,000 suits a small car.</summary>
    public float AntiRoll;

    /// <summary>In radians; more than 0 makes a body of two wheels in line lean into its turns as far as this.</summary>
    public float LeanAngle;

    /// <summary>Points of the share of <see cref="Torque"/> over the share of the redline; none takes a flat pull that falls past its middle.</summary>
    public ReadOnlyMemory<Vector2> TorqueCurve;

    public static WheeledDescription Default
    {
        get
        {
            WheeledDescription description = new WheeledDescription();
            description.IdleRpm = 900;
            description.RedlineRpm = 6000;
            description.TopSpeed = 25;
            description.Grip = 1;
            description.SlideGrip = 0.83f;
            return description;
        }
    }
}
