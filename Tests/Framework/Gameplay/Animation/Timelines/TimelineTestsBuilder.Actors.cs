using System;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation.Animators;
using Straylight.Framework.Gameplay.Animation.Graphs;

namespace Straylight.Framework.Gameplay.Animation.Tests.Timelines;

/// <summary>The builder's look inside the actors it plays, which only Animation's own tests may take; extensions' tests share the rest.</summary>
internal sealed partial class TimelineTestsBuilder
{
    public PoseGraphInstance HeroInstance
    {
        get
        {
            return Find(Hero).Instance;
        }
    }

    public PoseGraphInstance InnkeeperInstance
    {
        get
        {
            return Find(Innkeeper).Instance;
        }
    }

    /// <summary>Whether what plays into the actor's FullBody now is the clip.</summary>
    public bool IsPlaying(Entity actor, string path)
    {
        return Find(actor).IsPlaying(AnimatorDescription.FullBody, path);
    }

    public AnimatedActor Find(Entity actor)
    {
        return Animation.Animators.Find(actor) ?? throw new InvalidOperationException("The actor plays nothing.");
    }
}
