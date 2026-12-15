using System.Collections.Generic;

namespace Straylight.Framework.Gameplay.Animation.Skeletons;

/// <summary>
/// A named mask of a <see cref="SkeletonFile"/>: <see cref="Branches"/> weigh a joint and everything under it, a branch deeper
/// in the tree winning over one above, and <see cref="Joints"/> then weigh single joints. Joints neither names weigh nothing.
/// </summary>
public sealed class SkeletonFileMask
{
    public Dictionary<string, float> Branches = new Dictionary<string, float>();

    public Dictionary<string, float> Joints = new Dictionary<string, float>();
}
