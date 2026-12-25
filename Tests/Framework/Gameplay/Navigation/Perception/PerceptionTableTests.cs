using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Navigation.Perception;

namespace Straylight.Framework.Navigation.Tests.Perception;

/// <summary>Who sees whom within range, view and line of sight, losing sight, and hearing noises.</summary>
public sealed class PerceptionTableTests
{
    [Fact]
    public void APerceiverSeesWhatIsInItsViewAndRangeOnly()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        PerceptionTable perception = builder.Build().Perception;
        Entity watcher = builder.Watcher(Vector3.Zero, Vector3.UnitZ, PerceiverDescription.Default());
        Entity ahead = builder.Place(new Vector3(1, 0, 6));
        Entity behind = builder.Place(new Vector3(0, 0, -3));
        Entity beyond = builder.Place(new Vector3(0, 0, 12));
        perception.AddPerceivable(ahead, 1.6f, builder.Person);
        perception.AddPerceivable(behind, 1.6f, builder.Person);
        perception.AddPerceivable(beyond, 1.6f, builder.Person);

        builder.Run(0.25f);

        perception.CanSee(watcher, ahead).Should().BeTrue();
        perception.CanSee(watcher, behind).Should().BeFalse();
        perception.CanSee(watcher, beyond).Should().BeFalse();
        perception.GetSeen(watcher).Length.Should().Be(1);
    }

    [Fact]
    public void AWallBetweenHidesWhatIsBehindIt()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        PerceptionTable perception = builder.Build().Perception;
        builder.Box(new Vector3(0, 1.5f, 3), new Vector3(2, 1.5f, 0.2f));
        Entity watcher = builder.Watcher(Vector3.Zero, Vector3.UnitZ, PerceiverDescription.Default());
        Entity hidden = builder.Place(new Vector3(0, 0, 6));
        Entity clear = builder.Place(new Vector3(5, 0, 6));
        perception.AddPerceivable(hidden, 1.6f, builder.Person);
        perception.AddPerceivable(clear, 1.6f, builder.Person);
        PerceiverDescription seeThrough = PerceiverDescription.Default();
        seeThrough.NeedsLineOfSight = false;
        Entity knowing = builder.Watcher(new Vector3(0.5f, 0, 0), Vector3.UnitZ, seeThrough);

        builder.Run(0.25f);

        perception.CanSee(watcher, hidden).Should().BeFalse();
        perception.CanSee(watcher, clear).Should().BeTrue();
        perception.CanSee(knowing, hidden).Should().BeTrue();
    }

    [Fact]
    public void SeeingAndLosingAreToldOnceEach()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        PerceptionTable perception = builder.Build().Perception;
        Entity watcher = builder.Watcher(Vector3.Zero, Vector3.UnitZ, PerceiverDescription.Default());
        Entity walker = builder.Place(new Vector3(0, 0, 5));
        perception.AddPerceivable(walker, 1.6f, builder.Person);
        List<PerceptionEvent> seen = new List<PerceptionEvent>();
        List<PerceptionEvent> lost = new List<PerceptionEvent>();

        for (int i = 0; i < 30; i++)
        {
            builder.Frame();
            seen.AddRange(perception.Seen.ToArray());
            lost.AddRange(perception.Lost.ToArray());
        }

        builder.Transforms.SetWorld(walker, new Vector3(0, 0, -5), Quaternion.Identity);
        for (int i = 0; i < 30; i++)
        {
            builder.Frame();
            seen.AddRange(perception.Seen.ToArray());
            lost.AddRange(perception.Lost.ToArray());
        }

        seen.Should().ContainSingle();
        seen[0].Perceiver.Should().Be(watcher);
        seen[0].Target.Should().Be(walker);
        seen[0].Kind.Should().Be(builder.Person);
        seen[0].Point.Should().Be(new Vector3(0, 1.6f, 5));
        lost.Should().ContainSingle();
        lost[0].Point.Should().Be(new Vector3(0, 1.6f, -5));
    }

    [Fact]
    public void PerceiversLookAtTheirIntervalSpreadOverIt()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        PerceptionTable perception = builder.Build().Perception;
        PerceiverDescription senses = PerceiverDescription.Default();
        senses.Interval = 0.5f;
        for (int i = 0; i < 30; i++)
        {
            builder.Watcher(new Vector3(i, 0, 0), Vector3.UnitZ, senses);
        }

        int most = 0;
        int total = 0;
        for (int i = 0; i < 60; i++)
        {
            builder.Frame();
            most = Math.Max(most, perception.Looks);
            total += perception.Looks;
        }

        total.Should().BeCloseTo(60, 1);
        most.Should().BeLessThan(6);
    }

    [Fact]
    public void ATakenAwayTargetIsLostByThoseSeeingItAtTheNextUpdate()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        NavigationManager navigation = builder.Build();
        PerceptionTable perception = navigation.Perception;
        Entity watcher = builder.Watcher(Vector3.Zero, Vector3.UnitZ, PerceiverDescription.Default());
        Entity walker = builder.Place(new Vector3(0, 0, 5));
        perception.AddPerceivable(walker, 1.6f, builder.Person);
        builder.Run(0.25f);

        Entity[] destroyed = { walker };
        navigation.RemoveDestroyed(destroyed);
        builder.Frame();

        perception.Lost.Length.Should().Be(1);
        perception.Lost[0].Perceiver.Should().Be(watcher);
        perception.Lost[0].Target.Should().Be(walker);
        perception.Lost[0].Point.Should().Be(new Vector3(0, 1.6f, 5));
        perception.CanSee(watcher, walker).Should().BeFalse();
        navigation.Proximity.IsTracked(walker).Should().BeFalse();
    }

    [Fact]
    public void ANoiseIsHeardByThoseWithinTheirHearingTimesItsLoudness()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        PerceptionTable perception = builder.Build().Perception;
        PerceiverDescription senses = PerceiverDescription.Default();
        senses.HearingRange = 10;
        Entity near = builder.Watcher(new Vector3(4, 0, 0), Vector3.UnitZ, senses);
        Entity far = builder.Watcher(new Vector3(15, 0, 0), Vector3.UnitZ, senses);
        Entity maker = builder.Watcher(Vector3.Zero, Vector3.UnitZ, senses);

        perception.MakeNoise(Vector3.Zero, 1, maker, builder.Footstep);
        builder.Frame();
        PerceptionEvent[] quiet = perception.Heard.ToArray();
        perception.MakeNoise(Vector3.Zero, 2, maker, builder.Footstep);
        builder.Frame();
        PerceptionEvent[] loud = perception.Heard.ToArray();
        builder.Frame();

        quiet.Should().ContainSingle();
        quiet[0].Perceiver.Should().Be(near);
        quiet[0].Target.Should().Be(maker);
        quiet[0].Kind.Should().Be(builder.Footstep);
        loud.Select(heard => heard.Perceiver).Should().BeEquivalentTo(new[] { near, far });
        perception.Heard.Length.Should().Be(0);
    }

    [Fact]
    public void AWatcherSeesEveryoneInRange()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        NavigationManager navigation = builder.Build();
        PerceiverDescription senses = PerceiverDescription.Default();
        senses.SightRange = 30;
        senses.SightAngle = MathF.Tau;
        senses.NeedsLineOfSight = false;
        Entity watcher = builder.Watcher(Vector3.Zero, Vector3.UnitZ, senses);
        for (int i = 0; i < 400; i++)
        {
            navigation.Proximity.Track(builder.Place(new Vector3(i % 20 - 10, 0, i / 20 - 10)), builder.Thing);
        }

        for (int i = 0; i < 400; i++)
        {
            navigation.Perception.AddPerceivable(builder.Place(new Vector3(i % 20 - 10, 0, i / 20 - 10)), 1.6f, builder.Person);
        }

        builder.Run(0.3f);

        navigation.Perception.GetSeen(watcher).Length.Should().Be(400);
    }

    [Theory]
    [InlineData(1e30f, 1f)]
    [InlineData(float.NaN, 1f)]
    [InlineData(-1f, 1f)]
    [InlineData(10f, float.PositiveInfinity)]
    [InlineData(10f, 201f)]
    public void SensesWithNoEndAreRefused(float sight, float hearing)
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        PerceptionTable perception = builder.Build().Perception;
        PerceiverDescription senses = PerceiverDescription.Default();
        senses.SightRange = sight;
        senses.HearingRange = hearing;
        Entity watcher = builder.Place(Vector3.Zero);

        Action add = () => perception.AddPerceiver(watcher, senses);

        add.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ANoiseHoweverLoudOrFarAnswers()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        PerceptionTable perception = builder.Build().Perception;
        Entity listener = builder.Watcher(new Vector3(4, 0, 0), Vector3.UnitZ, PerceiverDescription.Default());

        perception.MakeNoise(Vector3.Zero, 1e30f, Entity.None, builder.Footstep);
        perception.MakeNoise(new Vector3(1e30f, 0, 0), 1, Entity.None, builder.Footstep);
        perception.MakeNoise(Vector3.Zero, float.NaN, Entity.None, builder.Footstep);
        builder.Frame();

        perception.Heard.Length.Should().Be(1);
        perception.Heard[0].Perceiver.Should().Be(listener);
    }

    [Fact]
    public void APerceiverSeesOnlyTheKindItNotices()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        PerceptionTable perception = builder.Build().Perception;
        PerceiverDescription senses = PerceiverDescription.Default();
        senses.Notices = builder.Person;
        Entity watcher = builder.Watcher(Vector3.Zero, Vector3.UnitZ, senses);
        Entity person = builder.Place(new Vector3(0, 0, 5));
        perception.AddPerceivable(person, 1.6f, builder.Person);
        perception.AddPerceivable(builder.Place(new Vector3(1, 0, 5)), 1.6f, builder.Thing);

        builder.Run(0.25f);

        perception.GetSeen(watcher).ToArray().Should().Equal(person);
    }

    [Fact]
    public void WhatIsNearIsSeenWhateverTheAngleButNotThroughAWall()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        PerceptionTable perception = builder.Build().Perception;
        PerceiverDescription senses = PerceiverDescription.Default();
        senses.NearRange = 1.5f;
        Entity watcher = builder.Watcher(Vector3.Zero, Vector3.UnitZ, senses);
        builder.Box(new Vector3(-0.7f, 1.5f, 0), new Vector3(0.1f, 1.5f, 1));
        Entity near = builder.Place(new Vector3(0, 0, -1.4f));
        perception.AddPerceivable(near, 1.6f, builder.Person);
        perception.AddPerceivable(builder.Place(new Vector3(0, 0, -1.7f)), 1.6f, builder.Person);
        perception.AddPerceivable(builder.Place(new Vector3(-1.2f, 0, 0)), 1.6f, builder.Person);

        builder.Run(0.25f);

        perception.GetSeen(watcher).ToArray().Should().Equal(near);
    }

    [Fact]
    public void LooksPastTheFramesRaysComeFirstInTheNext()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        PerceptionTable perception = builder.Build().Perception;
        PerceiverDescription senses = PerceiverDescription.Default();
        senses.Interval = 0.05f;
        for (int i = 0; i < 100; i++)
        {
            builder.Watcher(new Vector3(i * 40, 0, 0), Vector3.UnitZ, senses);
            perception.AddPerceivable(builder.Place(new Vector3(i * 40, 0, 2)), 1.6f, builder.Person);
        }

        perception.RaysPerFrame = 10;
        int seen = 0;
        for (int frame = 0; frame < 14; frame++)
        {
            builder.Frame();
            perception.Rays.Should().BeLessThanOrEqualTo(10);
            seen += perception.Seen.Length;
        }

        seen.Should().Be(100);
    }

    [Fact]
    public void AHeardNoiseTellsHowLoudItWas()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        PerceptionTable perception = builder.Build().Perception;
        builder.Watcher(new Vector3(2, 0, 0), Vector3.UnitZ, PerceiverDescription.Default());

        perception.MakeNoise(Vector3.Zero, 0.7f, Entity.None, builder.Footstep);
        builder.Frame();

        perception.Heard[0].Loudness.Should().Be(0.7f);
    }

    [Theory]
    [InlineData(-1f)]
    [InlineData(10.5f)]
    [InlineData(float.NaN)]
    public void ANearRangeBeyondTheSightIsRefused(float near)
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        PerceptionTable perception = builder.Build().Perception;
        PerceiverDescription senses = PerceiverDescription.Default();
        senses.NearRange = near;
        Entity watcher = builder.Place(Vector3.Zero);

        Action add = () => perception.AddPerceiver(watcher, senses);

        add.Should().Throw<ArgumentException>();
    }
}
