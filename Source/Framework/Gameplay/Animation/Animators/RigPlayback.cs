using System;
using System.Collections.Generic;

using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.Animators;

/// <summary>
/// What every character posed on its model's own rig shares: the rig as its own skeleton and body, with a channel for each of the
/// model's morphs, the binding that skins it and where its skin reaches.
/// </summary>
internal sealed class RigPlayback
{
    public RigPlayback(Rig rig)
    {
        Rig = rig;
        Skeleton = Skeleton.FromRig(rig.Names, rig.Parents, rig.Rest);
        Body = new Body(Skeleton, rig.Rest, rig.Morphs);
        Binding = new RigBinding(rig, Skeleton);
        Reach = new SkinReach(rig);
    }

    public readonly Rig Rig;

    public readonly Skeleton Skeleton;

    public readonly Body Body;

    public readonly RigBinding Binding;

    public readonly SkinReach Reach;
}
