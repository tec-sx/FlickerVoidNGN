using System;
using System.Collections.Generic;

namespace Straylight.Framework.Gameplay.Animation.Clips;

/// <summary>How a clip is built: whether it loops, what its root motion does, its compression and what its file adds.</summary>
public sealed class ClipOptions
{
    public bool Loop = true;

    public RootMotionMode RootMotion = RootMotionMode.Mover;

    public CompressionSettings Compression = CompressionSettings.Body;

    /// <summary>The speed to use in place of the one measured from root motion, for clips made in place.</summary>
    public float? Speed;

    public IReadOnlyList<string> Tags = Array.Empty<string>();

    public IReadOnlyList<ClipEvent> Events = Array.Empty<ClipEvent>();

    public IReadOnlyList<ClipWarp> Warps = Array.Empty<ClipWarp>();

    /// <summary>Curves from the clip's file, as keys, sampled at the clip's frames.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<CurveKey>> Curves = new Dictionary<string, IReadOnlyList<CurveKey>>();

    /// <summary>A copy to change; its lists are shared.</summary>
    public ClipOptions Copy()
    {
        return (ClipOptions)MemberwiseClone();
    }
}
