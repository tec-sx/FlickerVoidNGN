using System;
using System.Collections.Generic;
using Straylight.Extensions.Gameplay.Character.Feet;
using Straylight.Framework.Gameplay.Animation;
using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Tests;
using Straylight.Framework.Gameplay.Animation.Tests.Procedural;
using Straylight.Framework.Gameplay.Animation.Tests.Skeletons;

namespace Straylight.Extensions.Gameplay.Character.Tests.Feet;

public sealed class ClipFootstepsTests
{
    [Fact]
    public void AFootIsPlantedWhileItIsNearItsLowest()
    {
        Clip clip = new ClipFootstepsTestsBuilder().WithStep().Build();

        IReadOnlyList<ClipFootstep> steps = ClipFootsteps.Measure(clip);

        steps.Select(static step => step.Side).Should().Equal("Left", "Right");
        steps[0].Start.Should().Be(0);
        steps[0].End.Should().BeApproximately(15 / 30.0, 1e-4);
        steps[1].Start.Should().BeApproximately(15 / 30.0, 1e-4);
        steps[1].End.Should().BeApproximately(1, 1e-4);
    }

    [Fact]
    public void FeetThatNeverLiftArePlantedThroughout()
    {
        Clip clip = new ClipFootstepsTestsBuilder().Build();

        IReadOnlyList<ClipFootstep> steps = ClipFootsteps.Measure(clip);

        steps.Should().HaveCount(2);
        steps.Should().OnlyContain(static step => step.Start == 0 && Math.Abs(step.End - 1) < 1e-4);
    }

    [Fact]
    public void FindsFeetNamedOtherwiseByTheirSideAndTakesTheLowestJointOfEach()
    {
        Clip clip = new ClipFootstepsTestsBuilder().WithFoxFeet().WithStep().Build();

        IReadOnlyList<ClipFootstep> steps = ClipFootsteps.Measure(clip);

        steps.Select(static step => step.Side).Should().Equal("Left", "Right");
        steps[0].End.Should().BeApproximately(15 / 30.0, 1e-4);
        steps[1].Start.Should().BeApproximately(15 / 30.0, 1e-4);
    }
}
