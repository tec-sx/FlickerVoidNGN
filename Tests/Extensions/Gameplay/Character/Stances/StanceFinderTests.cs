using Straylight.Extensions.Gameplay.Character.Stances;
using System;
using System.IO;
using System.Numerics;
using Straylight.Framework.Gameplay.Animation.Animators;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Tests;
using Straylight.Framework.Gameplay.Animation.Timelines;
using static Straylight.Extensions.Gameplay.Character.Tests.Stances.StanceFinderTestsBuilder;
using static Straylight.Framework.Gameplay.Animation.Tests.Timelines.TimelineTestsBuilder;
using CompiledTimeline = Straylight.Framework.Gameplay.Animation.Timelines.Timeline;

namespace Straylight.Extensions.Gameplay.Character.Tests.Stances;

public sealed class StanceFinderTests : IDisposable
{
    private const float Frame = 1 / 30f;

    private static readonly string[] FullBody = new string[] { "FullBody" };

    private static readonly GraphNode[] NoNodes = Array.Empty<GraphNode>();

    private readonly StanceFinderTestsBuilder _builder = new();

    public void Dispose()
    {
        _builder.Dispose();
    }

    /// <summary>The length of the Hero's left arm, from its spine to its hand, with a reach.</summary>
    private static float LimbLength
    {
        get
        {
            return MathF.Sqrt(0.08f) + 0.5f;
        }
    }

    [Fact]
    public void RefusesAStanceAtABindingItsTimelineHasNot()
    {
        TimelineFile nowhere = ReadWithStance(TimelineOf("", "\"stance\": { \"at\": " + Place("Chair", TimelinePlace.Reach) + " }"));

        Action stance = () => CompiledTimeline.Compile("Bad", nowhere, FullBody, NoNodes);

        stance.Should().Throw<InvalidDataException>().WithMessage("*Chair*");
    }

    [Fact]
    public void SaysAStanceIsAtItsOwnPlayer()
    {
        TimelineFile timeline = ReadWithStance(TimelineOf("", "\"stance\": { \"at\": { \"binding\": \"Actor\" } }"));

        CompiledTimeline compiled = CompiledTimeline.Compile("Use", timeline, FullBody, NoNodes);

        TimelineProblem problem = compiled.Problems.Should().ContainSingle().Subject;
        problem.Lane.Should().Be(-1);
        problem.Text.Should().Be("Its stance stands its player before itself.");
    }

    [Fact]
    public void ATimelineFileGivesItsStanceItsPlaceLimbAndDistance()
    {
        string fields = "\"stance\": { \"at\": " + Place("Door", "Handle") + ", \"limb\": \"Foreleg.Right\", \"distance\": 0.8 }";
        TimelineFile file = ReadWithStance(TimelineOf("", fields));

        TimelineStance stance = file.FindBlock(TimelineStance.Name).Should().BeOfType<TimelineStance>().Subject;
        stance.At.Binding.Should().Be("Door");
        stance.At.Place.Should().Be("Handle");
        stance.Limb.Should().Be("Foreleg.Right");
        stance.Distance.Should().BeApproximately(0.8f, 1e-6f);
    }

    [Fact]
    public void ReachesForTheTargetsReachPointAtTheHeightTheStanceTouches()
    {
        _builder.WithReachPoint(Point(new Vector3(0, 0.5f, 0), Vector3.UnitZ, twoSided: true, span: 1));
        _builder.Build(Reaching(Lane("Actor", "reach", Reach())));
        _builder.Stances.TryStance(_builder.Hero, Name, _builder.Door, Vector3.Zero, out Stance stance).Should().BeTrue();

        _builder.TryFind(TimelinePlace.Reach, out AnimationTarget reach).Should().BeTrue();

        reach.Position.Should().BeApproximately(stance.Reach, 1e-4f);
        float lowest = (StanceSolver.ComfortHeight * 1.3f) - (StanceSolver.ComfortBand * LimbLength);
        reach.Position.Y.Should().BeApproximately(lowest, 1e-3f, "it touches the leaf as low as its arm likes to, above the point");
    }

    [Fact]
    public void TheHandArrivesWhereTheStanceReaches()
    {
        _builder.WithReachPoint(Point(new Vector3(0, 0.5f, 0), Vector3.UnitZ, twoSided: true, span: 1));
        _builder.Build(Reaching(Lane("Actor", "reach", Reach())));
        _builder.Stances.TryStance(_builder.Hero, Name, _builder.Door, new Vector3(1, 0, 3), out Stance stance).Should().BeTrue();
        _builder.Timelines.Place(stance.Position, stance.Rotation);
        _builder.Timelines.Start();

        _builder.Timelines.Play(Frame, 5);

        _builder.Player.TryPlace(_builder.Hero, "hand_l", out AnimationTarget hand).Should().BeTrue();
        Vector3.Distance(hand.Position, stance.Reach).Should().BeLessThan(0.02f, "the timeline's reach is asked of the finder each frame");
    }

    [Fact]
    public void APawReachesItsPlaceOnAScaledCharacter()
    {
        _builder.WithScale(0.012f).WithReachPoint(Point(new Vector3(0, 1, 0), Vector3.UnitZ, twoSided: true));
        _builder.Build(Reaching(Lane("Actor", "reach", Reach())));
        _builder.Stances.TryStance(_builder.Hero, Name, _builder.Door, new Vector3(1, 0, 3), out Stance stance).Should().BeTrue();
        _builder.Timelines.Place(stance.Position, stance.Rotation);
        _builder.Timelines.Start();

        _builder.Timelines.Play(Frame, 5);

        _builder.Player.TryPlace(_builder.Hero, "hand_l", out AnimationTarget hand).Should().BeTrue();
        Vector3.Distance(hand.Position, stance.Reach).Should().BeLessThan(0.02f);
        stance.Short.Should().Be(0);
    }

    [Fact]
    public void TheStandPlaceIsTheStanceFromWhereThePlayerStands()
    {
        _builder.WithReachPoint(Point(new Vector3(0, 1.2f, 0), Vector3.UnitZ, twoSided: true));
        string warp = Clip("warp", 0, 1, "\"target\": " + Place("Door", StanceFinder.Stand));
        _builder.Build(Reaching(Lane("Actor", "warp", warp)));
        _builder.Timelines.Place(new Vector3(2, 0, 2), Quaternion.Identity);
        _builder.Timelines.Start();
        _builder.Timelines.Play(Frame, 3);
        _builder.Stances.TryStance(_builder.Hero, Name, _builder.Door, new Vector3(2, 0, 2), out Stance stance).Should().BeTrue();

        _builder.TryFind(StanceFinder.Stand, out AnimationTarget stand).Should().BeTrue();

        stand.Position.Should().BeApproximately(stance.Position, 1e-4f);
        stand.Rotation.Should().BeApproximately(stance.Rotation, 1e-4f);
        stance.Position.Z.Should().BeGreaterThan(0.3f, "it stands on the side of the door it comes from");
        _builder.Timelines.Manager.Told().Should().NotContain(StanceFinder.Stand, "the warp's Stand is the finder's, no place to fall back from");
    }

    [Fact]
    public void FindsNothingForATimelineWithoutAStance()
    {
        _builder.WithReachPoint(Point(new Vector3(0, 1.2f, 0), Vector3.UnitZ, twoSided: true));
        _builder.Build(Timeline(Lane("Actor", "reach", Reach())));

        _builder.TryFind(StanceFinder.Stand, out _).Should().BeFalse();
        _builder.TryFind(TimelinePlace.Reach, out _).Should().BeFalse("the animation finds the reach point itself");
        _builder.Stances.TryStance(_builder.Hero, Name, _builder.Door, Vector3.Zero, out _).Should().BeFalse();
    }

    [Fact]
    public void FindsNoStanceForAPlayerWithoutTheTimelineOrATargetGone()
    {
        _builder.Build(Reaching(Lane("Actor", "reach", Reach())));

        _builder.Stances.TryStance(_builder.Hero, "Use.Window", _builder.Door, Vector3.Zero, out _).Should().BeFalse();
        _builder.Timelines.Destroy(_builder.Door);
        _builder.Stances.TryStance(_builder.Hero, Name, _builder.Door, Vector3.Zero, out _).Should().BeFalse();
    }
}
