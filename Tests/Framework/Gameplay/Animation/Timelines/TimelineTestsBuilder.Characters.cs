using System;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation.Animators;
using Straylight.Framework.Gameplay.Animation.Graphs;

namespace Straylight.Framework.Gameplay.Animation.Tests.Timelines;

/// <summary>The builder's look inside the characters it plays, which only Animation's own tests may take; extensions' tests share the rest.</summary>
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

    /// <summary>Whether what plays into the character's FullBody now is the clip.</summary>
    public bool IsPlaying(Entity character, string path)
    {
        return Find(character).IsPlaying(AnimatorDescription.FullBody, path);
    }

    public AnimatedCharacter Find(Entity character)
    {
        return Animation.Animators.Find(character) ?? throw new InvalidOperationException("The character plays nothing.");
    }
}
