using System.Collections.Generic;

namespace Straylight.Framework.Gameplay.Animation.Skeletons;

/// <summary>How a <see cref="SkeletonFile"/>'s joints mirror: the axis the mirror plane faces, and pairs named by hand.</summary>
public sealed class SkeletonFileMirror
{
    /// <summary>The axis that crosses the mirror plane; the character's left and right lie along it.</summary>
    public MirrorAxis Axis = MirrorAxis.X;

    /// <summary>Joints that swap with each other, beside those whose names differ only by an <c>_l</c> and an <c>_r</c>.</summary>
    public Dictionary<string, string> Pairs = new Dictionary<string, string>();
}
