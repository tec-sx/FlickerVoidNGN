using System;
using System.Collections.Generic;

namespace Straylight.Framework.Gameplay.Animation.Clips;

/// <summary>
/// How closely a compressed clip follows its source: no joint's points (3 cm out from it, or as far as its farthest child
/// joint) may move further than the tolerance, which a joint's multiplier scales, such as 0.5 for the head.
/// </summary>
public sealed class CompressionSettings
{
    public string Name;

    public float Tolerance;

    /// <summary>How far out from a joint, at the least, its points are measured, in metres.</summary>
    public float PointDistance = ClipCompressor.PointDistance;

    /// <summary>The largest turn a joint may be off by, in radians, tightening the tolerance of joints that reach far; 0 for none.</summary>
    public float Rotation;

    /// <summary>The frames a second the clip is kept at; 0 keeps its source's.</summary>
    public int Rate;

    /// <summary>Whether tracks that never leave the rest pose are folded away.</summary>
    public bool FoldRest = true;

    /// <summary>Whether tracks that never move are kept as one value.</summary>
    public bool KeepStill = true;

    /// <summary>Whether a curve keeps only the frames that hold it within <see cref="CurveTolerance"/>, rather than every frame.</summary>
    public bool ReduceCurves;

    /// <summary>How far a reduced curve may stray from its source's value at any frame.</summary>
    public float CurveTolerance = 0.001f;

    /// <summary>Multipliers of the tolerance by joint name.</summary>
    public Dictionary<string, float> Joints = new Dictionary<string, float>(StringComparer.Ordinal);

    public CompressionSettings(string name, float tolerance)
    {
        Name = name;
        Tolerance = tolerance;
    }

    /// <summary>The default: one millimetre.</summary>
    public static CompressionSettings Body
    {
        get
        {
            return new CompressionSettings("Body", 0.001f);
        }
    }

    /// <summary>A quarter of a millimetre, for close shots of hands and faces.</summary>
    public static CompressionSettings Fine
    {
        get
        {
            return new CompressionSettings("Fine", 0.00025f);
        }
    }

    /// <summary>Four millimetres, for far crowds.</summary>
    public static CompressionSettings Crowd
    {
        get
        {
            return new CompressionSettings("Crowd", 0.004f);
        }
    }

    /// <summary>A copy to change, with its own multipliers.</summary>
    public CompressionSettings Copy()
    {
        CompressionSettings copy = (CompressionSettings)MemberwiseClone();
        copy.Joints = new Dictionary<string, float>(Joints, StringComparer.Ordinal);
        return copy;
    }

    /// <summary>The preset of that name, or null.</summary>
    public static CompressionSettings? FindPreset(string name)
    {
        switch (name)
        {
            case "Body":
                return Body;
            case "Fine":
                return Fine;
            case "Crowd":
                return Crowd;
            default:
                return null;
        }
    }

    public float GetTolerance(string joint)
    {
        return Tolerance * Joints.GetValueOrDefault(joint, 1);
    }
}
