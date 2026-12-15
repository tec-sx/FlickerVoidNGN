using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;
using Straylight.Framework.Gameplay.Animation.BlendSpaces;
using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Playables;
using Straylight.Framework.Gameplay.Animation.Poses;
using Straylight.Framework.Gameplay.Animation.Skeletons;
using Straylight.Framework.Gameplay.Animation.Tests.Clips;
using static Straylight.Framework.Gameplay.Animation.Tests.BlendSpaces.BlendSpaceTestsBuilder;
using static Straylight.Framework.Gameplay.Animation.Tests.Graphs.PoseGraphTestsBuilder;

namespace Straylight.Framework.Gameplay.Animation.Tests.BlendSpaces;

public class BlendSpaceTests
{
    private const string Idle = "Idle.slclip";
    private const string Walk = "Walk.slclip";
    private const string Run = "Run.slclip";
    private const string Forward = "Forward.slclip";
    private const string Left = "Left.slclip";
    private const string Right = "Right.slclip";
    private const string Back = "Back.slclip";

    private readonly BlendSpaceTestsBuilder _builder = new();

    [Fact]
    public void ExamplesOnASpeedAxisStandAtTheSpeedsTheirClipsMoveAndWeighByTheSegmentAroundThePoint()
    {
        _builder.WithAxis("Speed", BlendSpaceMeasure.Speed)
            .WithWalk(Idle, Vector3.Zero)
            .WithWalk(Walk, new Vector3(0, 0, 1.5f))
            .WithWalk(Run, new Vector3(0, 0, 4))
            .WithExample(Idle).WithExample(Walk).WithExample(Run);

        BlendSpace space = _builder.Build();

        space.GetPosition(0, 0).Should().BeApproximately(0, 1e-4f);
        space.GetPosition(1, 0).Should().BeApproximately(1.5f, 1e-4f);
        space.GetPosition(2, 0).Should().BeApproximately(4, 1e-4f);
        Weigh(space, 1.5f).Should().Equal([0f, 1, 0], Near);
        Weigh(space, 0.75f).Should().Equal([0.5f, 0.5f, 0], Near);
        Weigh(space, 2.75f).Should().Equal([0, 0.5f, 0.5f], Near);
        Weigh(space, 6).Should().Equal([0f, 0, 1], Near);
    }

    [Fact]
    public void ExamplesOnADirectionAxisStandWhereTheirClipsHeadAndOneHeadingBackStandsAtBothEnds()
    {
        _builder.WithAxis("Direction", BlendSpaceMeasure.Direction)
            .WithWalk(Forward, new Vector3(0, 0, 1))
            .WithWalk(Left, new Vector3(1, 0, 0))
            .WithWalk(Right, new Vector3(-1, 0, 0))
            .WithWalk(Back, new Vector3(0, 0, -1))
            .WithExample(Forward).WithExample(Left).WithExample(Right).WithExample(Back);

        BlendSpace space = _builder.Build();

        space.ExampleCount.Should().Be(5);
        space.GetPosition(0, 0).Should().BeApproximately(0, 1e-3f);
        space.GetPosition(1, 0).Should().BeApproximately(90, 1e-3f);
        space.GetPosition(2, 0).Should().BeApproximately(-90, 1e-3f);
        float[] back = [space.GetPosition(3, 0), space.GetPosition(4, 0)];
        back.Order().Should().Equal([-180f, 180], Near);
        space.GetClipIndex(4).Should().Be(3);
        WeighClips(space, -170).Should().Equal([0, 0, 1 / 9f, 8 / 9f], Near);
        WeighClips(space, 190).Should().Equal([0, 0, 1 / 9f, 8 / 9f], Near);
        WeighClips(space, 170).Should().Equal([0, 1 / 9f, 0, 8 / 9f], Near);
        WeighClips(space, 45).Should().Equal([0.5f, 0.5f, 0, 0], Near);
    }

    [Fact]
    public void EveryExampleWeighsWholeAtItsPlaceAndItsNeighboursShareTheEdgesBetweenThem()
    {
        _builder.WithAxis("Speed").WithAxis("Direction")
            .WithExamplesAt([0, -90], [4, -90], [0, 90], [4, 90], [2, 0]);

        BlendSpace space = _builder.Build();

        for (int example = 0; example < 5; example++)
        {
            float[] place = [space.GetPosition(example, 0), space.GetPosition(example, 1)];
            Weigh(space, place)[example].Should().BeApproximately(1, 1e-5f, $"at example {example}");
        }

        Weigh(space, 1.2f, -90).Should().Equal([0.7f, 0.3f, 0, 0, 0], Near);
        Weigh(space, 1, -45).Should().Equal([0.5f, 0, 0, 0, 0.5f], Near);
        Weigh(space, 3, 45).Should().Equal([0, 0, 0, 0.5f, 0.5f], Near);
        space.Faces.Should().HaveCount(4 * 3, "the centre joins each side of the square in a triangle");
        space.Faces.Should().AllSatisfy(static example => example.Should().BeInRange(0, 4));
    }

    [Theory]
    [InlineData("Square")]
    [InlineData("Grid")]
    [InlineData("Scattered")]
    public void InsideTheExamplesTheirWeightsPlaceThePointAmongThem(string layout)
    {
        _builder.WithAxis("Speed").WithAxis("Direction");
        switch (layout)
        {
            case "Square":
                _builder.WithExamplesAt([0, -90], [4, -90], [0, 90], [4, 90], [2, 0]);
                break;
            case "Grid":
                _builder.WithExamplesAt([0, -90], [2, -90], [4, -90], [0, 0], [2, 0], [4, 0], [0, 90], [2, 90], [4, 90]);
                break;
            default:
                _builder.WithExamplesAt([0, -90], [4, -90], [0, 90], [4, 90], [1.3f, -20], [2.9f, 35], [0.7f, 61], [3.4f, -70]);
                break;
        }

        BlendSpace space = _builder.Build();

        for (float speed = 0; speed <= 4; speed += 0.37f)
        {
            for (float direction = -90; direction <= 90; direction += 13.1f)
            {
                float[] weights = Weigh(space, speed, direction);
                float[] place = Place(space, weights);

                weights.Sum().Should().BeApproximately(1, 1e-5f);
                weights.Should().OnlyContain(weight => weight >= 0);
                place[0].Should().BeApproximately(speed, 1e-3f, $"at {speed}, {direction}");
                place[1].Should().BeApproximately(direction, 0.05f, $"at {speed}, {direction}");
            }
        }
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 2)]
    [InlineData(3, 2)]
    [InlineData(4, 3)]
    [InlineData(5, 3)]
    public void ExamplesScatteredInsideTheCornersStillPlaceEveryPointAmongThem(int seed, int axes)
    {
        Random random = new(seed);
        for (int axis = 0; axis < axes; axis++)
        {
            _builder.WithAxis($"Axis{axis}");
        }

        for (int corner = 0; corner < 1 << axes; corner++)
        {
            float[] place = [.. Enumerable.Range(0, axes).Select(axis => (corner >> axis) & 1).Select(static bit => (float)bit)];
            _builder.WithExamplesAt(place);
        }

        for (int inside = 0; inside < 8; inside++)
        {
            float[] place = [.. Enumerable.Range(0, axes).Select(_ => 0.05f + (0.9f * random.NextSingle()))];
            _builder.WithExamplesAt(place);
        }

        BlendSpace space = _builder.Build();

        for (int sample = 0; sample < 400; sample++)
        {
            float[] point = [.. Enumerable.Range(0, axes).Select(_ => random.NextSingle())];
            float[] weights = Weigh(space, point);
            float[] place = Place(space, weights);

            weights.Sum().Should().BeApproximately(1, 1e-5f);
            place.Should().Equal(point, static (actual, expected) => MathF.Abs(actual - expected) <= 1e-4f, $"at {string.Join(", ", point)}");
        }
    }

    [Fact]
    public void ThreeAxesWeighByTheTetrahedraAroundThePoint()
    {
        _builder.WithAxis("Speed").WithAxis("Direction").WithAxis("Slope")
            .WithExamplesAt(
                [0, -90, -0.5f], [4, -90, -0.5f], [0, 90, -0.5f], [4, 90, -0.5f],
                [0, -90, 0.5f], [4, -90, 0.5f], [0, 90, 0.5f], [4, 90, 0.5f],
                [2, 0, 0]);

        BlendSpace space = _builder.Build();

        for (int example = 0; example < 9; example++)
        {
            float[] at = [space.GetPosition(example, 0), space.GetPosition(example, 1), space.GetPosition(example, 2)];
            Weigh(space, at)[example].Should().BeApproximately(1, 1e-5f, $"at example {example}");
        }

        for (float speed = 0; speed <= 4; speed += 0.7f)
        {
            for (float direction = -90; direction <= 90; direction += 31)
            {
                for (float slope = -0.5f; slope <= 0.5f; slope += 0.23f)
                {
                    float[] weights = Weigh(space, speed, direction, slope);
                    float[] place = Place(space, weights);

                    weights.Sum().Should().BeApproximately(1, 1e-5f);
                    place[0].Should().BeApproximately(speed, 1e-3f);
                    place[1].Should().BeApproximately(direction, 0.05f);
                    place[2].Should().BeApproximately(slope, 1e-3f);
                }
            }
        }
    }

    [Fact]
    public void OutsideTheExamplesTheNearestPlaceOnTheirEdgesWeighs()
    {
        _builder.WithAxis("X").WithAxis("Y").WithExamplesAt([0, 0], [1, 0], [0, 1]);

        BlendSpace space = _builder.Build();

        Weigh(space, 1, 1).Should().Equal([0, 0.5f, 0.5f], Near);
        Weigh(space, 3, 3).Should().Equal([0, 0.5f, 0.5f], Near);
        Weigh(space, -1, 0.5f).Should().Equal([0.5f, 0, 0.5f], Near);
        Weigh(space, 0.25f, 0.25f).Should().Equal([0.5f, 0.25f, 0.25f], Near);
    }

    [Fact]
    public void FacesTheFileGivesTakeThePlaceOfDelaunays()
    {
        BlendSpaceTestsBuilder across = new();
        _builder.WithAxis("X").WithAxis("Y").WithExamplesAt([0, 0], [1, 0], [0, 1], [1, 1]).WithFace(0, 1, 2).WithFace(1, 3, 2);
        across.WithAxis("X").WithAxis("Y").WithExamplesAt([0, 0], [1, 0], [0, 1], [1, 1]).WithFace(0, 1, 3).WithFace(0, 3, 2);

        BlendSpace space = _builder.Build();
        BlendSpace other = across.Build();

        Weigh(space, 0.5f, 0.5f).Should().Equal([0, 0.5f, 0.5f, 0], Near);
        Weigh(other, 0.5f, 0.5f).Should().Equal([0.5f, 0, 0, 0.5f], Near);
    }

    [Fact]
    public void ExamplesOfDifferentLengthsKeepOnePhase()
    {
        _builder.WithAxis("Speed", BlendSpaceMeasure.Speed)
            .WithWalk(Walk, new Vector3(0, 0, 1.5f), frames: 31)
            .WithWalk(Run, new Vector3(0, 0, 4), frames: 16)
            .WithExample(Walk).WithExample(Run);
        BlendSpaceBinding binding = _builder.Bind();
        List<PassedClipEvent> events = [];
        PoseBuffer output = _builder.Body.CreatePose();
        PoseBuffer scratch = _builder.Body.CreatePose();

        float phase = binding.Step([2.75f], 0, 0.375f, 1, true, events, out _, out _);
        binding.Sample([2.75f], phase, output, scratch, []);

        phase.Should().BeApproximately(0.5f, 1e-5f);
        PoseBuffer walk = _builder.Sample(Walk, 0.5f);
        PoseBuffer run = _builder.Sample(Run, 0.25f);
        ShouldMatch(output, WeightedSum(_builder.Body, (walk, 0.5f), (run, 0.5f)), 1e-4f);
    }

    [Fact]
    public void BeyondTheFastestExampleItPlaysFasterToKeepUpWithTheSpeed()
    {
        _builder.WithAxis("Speed", BlendSpaceMeasure.Speed)
            .WithWalk(Idle, Vector3.Zero, frames: 31)
            .WithWalk(Run, new Vector3(0, 0, 4), frames: 16)
            .WithExample(Idle).WithExample(Run);
        BlendSpaceBinding binding = _builder.Bind();
        List<PassedClipEvent> events = [];

        float beyond = binding.Step([8], 0, 0.125f, 1, true, events, out _, out _);
        float between = binding.Step([2], 0, 0.15f, 1, true, events, out _, out _);
        float looped = binding.Step([8], 0.75f, 0.125f, 1, true, events, out _, out _);

        beyond.Should().BeApproximately(0.5f, 1e-5f);
        between.Should().BeApproximately(0.2f, 1e-5f);
        looped.Should().BeApproximately(0.25f, 1e-5f);
    }

    [Fact]
    public void BeyondTheFastestExampleItPlaysNoFasterThanTheSpeedAxisReaches()
    {
        _builder.WithAxis("Speed", BlendSpaceMeasure.Speed, maximum: 6)
            .WithWalk(Idle, Vector3.Zero, frames: 31)
            .WithWalk(Run, new Vector3(0, 0, 4), frames: 16)
            .WithExample(Idle).WithExample(Run);
        BlendSpaceBinding binding = _builder.Bind();

        float within = binding.Step([5], 0, 0.125f, 1, true, [], out _, out _);
        float beyond = binding.Step([8], 0, 0.125f, 1, true, [], out _, out _);

        within.Should().BeApproximately(0.3125f, 1e-5f);
        beyond.Should().BeApproximately(0.375f, 1e-5f);
    }

    [Fact]
    public void AnAxisRangeReachesBeyondItsExamplesWhichHoldTheirEdgeThere()
    {
        _builder.WithAxis("Lean", minimum: 1, maximum: 10).WithExamplesAt([0], [4]);

        BlendSpace space = _builder.Build();

        space.GetMinimum(0).Should().Be(0);
        space.GetMaximum(0).Should().Be(10);
        Weigh(space, 2).Should().Equal([0.5f, 0.5f], Near);
        Weigh(space, 7).Should().Equal([0f, 1], Near);
        space.GetGridLines(0).Should().Contain([0f, 4, 10]);
    }

    [Fact]
    public void TheGridKeepsItsLinesNoFurtherApartThanItsDivisionsOfEachAxis()
    {
        _builder.WithAxis("Lean").WithAxis("Turn").WithExamplesAt([0, 0], [4, 0], [0, 2]);
        _builder.File.Grid = [4, 2];
        BlendSpaceTestsBuilder unset = new BlendSpaceTestsBuilder().WithAxis("Lean").WithExamplesAt([0], [1]);

        BlendSpace space = _builder.Build();
        BlendSpace fine = unset.Build();

        space.GetGridLines(0).Should().Equal([0f, 1, 2, 3, 4], Near);
        space.GetGridLines(1).Should().Equal([0f, 1, 2], Near);
        fine.GetGridLines(0).Should().HaveCount(65);
    }

    [Fact]
    public void AnExamplesRatePlaysItsClipFasterAndMeasuresItFaster()
    {
        _builder.WithAxis("Speed", BlendSpaceMeasure.Speed)
            .WithWalk(Idle, Vector3.Zero)
            .WithWalk(Walk, new Vector3(0, 0, 1.5f), frames: 31)
            .WithExample(Idle).WithExample(Walk).WithExampleAtRate(Walk, 2);
        BlendSpace space = _builder.Build();
        BlendSpaceBinding binding = _builder.Bind();

        float phase = binding.Step([3], 0, 0.25f, 1, true, [], out _, out _);

        space.GetPosition(2, 0).Should().BeApproximately(3, 1e-4f);
        space.Clips.Should().HaveCount(3);
        space.GetClipRate(space.GetClipIndex(2)).Should().Be(2);
        phase.Should().BeApproximately(0.5f, 1e-5f);
    }

    [Fact]
    public void WithoutSyncEveryClipPlaysOnItsOwnTimeAtItsRate()
    {
        _builder.WithAxis("Speed", BlendSpaceMeasure.Speed)
            .WithWalk(Walk, new Vector3(0, 0, 1.5f), frames: 31)
            .WithWalk(Run, new Vector3(0, 0, 4), frames: 16)
            .WithExample(Walk).WithExampleAtRate(Run, 2);
        _builder.File.Sync = BlendSpaceSync.None;
        BlendSpaceBinding binding = _builder.Bind();
        PoseBuffer output = _builder.Body.CreatePose();
        PoseBuffer scratch = _builder.Body.CreatePose();

        float phase = binding.Step([4.75f], 0, 0.6f, 1, true, [], out _, out _);
        binding.Sample([4.75f], phase, output, scratch, []);

        phase.Should().BeApproximately(0.6f, 1e-5f);
        binding.Space.GetTime(1, phase).Should().BeApproximately(0.2f, 1e-4f);
        PoseBuffer walk = _builder.Sample(Walk, 0.6f);
        PoseBuffer run = _builder.Sample(Run, 0.2f);
        ShouldMatch(output, WeightedSum(_builder.Body, (walk, 0.5f), (run, 0.5f)), 1e-4f);
    }

    [Fact]
    public void PhaseSyncMatchesTheClipsFootstepsSoTheirFeetLandTogether()
    {
        Clip walk = new ClipFootstepsTestsBuilder()
            .WithPlants(static time => time < 0.21f || time > 0.79f, static time => time > 0.29f && time < 0.69f)
            .Build();
        Clip run = new ClipFootstepsTestsBuilder().WithFrames(16)
            .WithPlants(static time => time > 0.19f && time < 0.26f, static time => time > 0.29f && time < 0.46f)
            .Build();
        _builder.WithAxis("Lean").WithClip(Walk, walk).WithClip(Run, run).WithExample(Walk, 0).WithExample(Run, 1);
        _builder.File.Sync = BlendSpaceSync.Phase;

        BlendSpace space = _builder.Build();

        space.GetTime(0, 0).Should().BeApproximately(0.8f, 1e-4f);
        space.GetTime(0, 0.25f).Should().BeApproximately(0.05f, 1e-4f);
        space.GetTime(0, 0.5f).Should().BeApproximately(0.3f, 1e-4f);
        space.GetTime(1, 0).Should().BeApproximately(0.2f, 1e-4f);
        space.GetTime(1, 0.5f).Should().BeApproximately(0.3f, 1e-4f);
        space.GetTime(1, 0.6f).Should().BeApproximately(0.38f, 1e-4f);
        space.GetPhase(1, 0.38f).Should().BeApproximately(0.6f, 1e-4f);
        space.GetPhase(0, 0.05f).Should().BeApproximately(0.25f, 1e-4f);
    }

    [Fact]
    public void PhaseSyncMatchesTheMarkersARegisteredMeasurerFinds()
    {
        Clip walk = new ClipFootstepsTestsBuilder().Build();
        Clip run = new ClipFootstepsTestsBuilder().WithFrames(16).Build();
        _builder.Types.RegisterPhases(HalvesPhases.Name, new HalvesPhases());
        _builder.WithAxis("Lean").WithClip(Walk, walk).WithClip(Run, run).WithExample(Walk, 0).WithExample(Run, 1);
        _builder.File.Sync = BlendSpaceSync.Phase;
        _builder.File.Phases = HalvesPhases.Name;

        BlendSpace space = _builder.Build();

        space.GetTime(0, 0).Should().BeApproximately(0.2f * walk.Duration, 1e-4f, "phase 0 is at the marker of the least name");
        space.GetTime(0, 0.5f).Should().BeApproximately(0.7f * walk.Duration, 1e-4f);
        space.GetTime(1, 0.25f).Should().BeApproximately(0.45f * run.Duration, 1e-4f);
    }

    [Fact]
    public void RegisteringTwoMeasurersOfOneNameIsRefused()
    {
        AnimationTypes types = new();
        types.RegisterPhases(HalvesPhases.Name, new HalvesPhases());

        Action twice = () => types.RegisterPhases(HalvesPhases.Name, new HalvesPhases());
        Action footsteps = () => types.RegisterPhases(BlendSpaceFile.Footsteps, new HalvesPhases());

        twice.Should().Throw<InvalidOperationException>().WithMessage("*Halves*twice*");
        footsteps.Should().Throw<InvalidOperationException>("the animation finds footsteps itself");
        types.FindPhases(HalvesPhases.Name).Should().BeOfType<HalvesPhases>();
        types.FindPhases("Strokes").Should().BeNull();
    }

    [Fact]
    public void PhaseSyncCanMatchTheClipsEventsNamedAlike()
    {
        _builder.WithAxis("Speed", BlendSpaceMeasure.Speed)
            .WithWalk(Walk, new Vector3(0, 0, 1.5f), frames: 31, events: [new ClipEvent("Foot.Right", 0.3f), new ClipEvent("Sound", 0.5f), new ClipEvent("Foot.Left", 0.8f)])
            .WithWalk(Run, new Vector3(0, 0, 4), frames: 16, events: [new ClipEvent("Foot.Left", 0.2f), new ClipEvent("Foot.Right", 0.3f)])
            .WithExample(Walk).WithExample(Run);
        _builder.File.Sync = BlendSpaceSync.Phase;
        _builder.File.Phases = "Foot.";
        BlendSpaceBinding binding = _builder.Bind();
        PoseBuffer output = _builder.Body.CreatePose();
        PoseBuffer scratch = _builder.Body.CreatePose();
        List<PassedClipEvent> events = [];

        float phase = binding.Step([2.75f], 0.4f, 0.2f, 1, true, events, out _, out _);
        binding.Sample([2.75f], 0.5f, output, scratch, []);

        phase.Should().BeApproximately(0.4f + (0.2f / 0.75f), 1e-5f);
        events.Select(static passed => passed.Name).Should().Equal("Foot.Right");
        events[0].Delay.Should().BeApproximately(0.075f, 1e-4f);
        PoseBuffer walk = _builder.Sample(Walk, 0.3f);
        PoseBuffer run = _builder.Sample(Run, 0.3f);
        ShouldMatch(output, WeightedSum(_builder.Body, (walk, 0.5f), (run, 0.5f)), 1e-4f);
    }

    [Fact]
    public void TheSpacesRootMotionTakesThePlaceOfItsClips()
    {
        _builder.WithAxis("Speed", BlendSpaceMeasure.Speed)
            .WithWalk(Idle, Vector3.Zero, frames: 31)
            .WithWalk(Run, new Vector3(0, 0, 4), frames: 16)
            .WithExample(Idle).WithExample(Run);
        BlendSpaceBinding own = _builder.Bind();
        _builder.File.RootMotion = RootMotionMode.Animation;
        BlendSpace moved = _builder.Build();
        _builder.File.RootMotion = RootMotionMode.None;
        BlendSpace held = _builder.Build();
        BlendSpaceBinding moving = new(moved, _builder.Body);
        BlendSpaceBinding still = new(held, _builder.Body);

        own.Step([4], 0, 0.25f, 1, true, [], out _, out bool ownMoves);
        float extrapolated = own.Step([8], 0, 0.125f, 1, true, [], out _, out _);
        moving.Step([4], 0, 0.25f, 1, true, [], out JointTransform motion, out bool moves);
        float kept = still.Step([8], 0, 0.125f, 1, true, [], out _, out bool stillMoves);

        ownMoves.Should().BeFalse();
        extrapolated.Should().BeApproximately(0.5f, 1e-5f);
        moves.Should().BeTrue();
        motion.Translation.Should().BeApproximately(new Vector3(0, 0, 1), 1e-3f);
        stillMoves.Should().BeFalse();
        kept.Should().BeApproximately(0.25f, 1e-5f);
    }

    [Fact]
    public void TheExampleWeighingMostSendsItsEvents()
    {
        _builder.WithAxis("Speed", BlendSpaceMeasure.Speed)
            .WithWalk(Walk, new Vector3(0, 0, 1), frames: 31, events: [new ClipEvent("WalkStep", 0.5f)])
            .WithWalk(Run, new Vector3(0, 0, 3), frames: 31, events: [new ClipEvent("RunStep", 0.5f)])
            .WithExample(Walk).WithExample(Run);
        BlendSpaceBinding binding = _builder.Bind();
        List<PassedClipEvent> walking = [];
        List<PassedClipEvent> running = [];

        binding.Step([1.5f], 0.4f, 0.2f, 1, true, walking, out _, out _);
        binding.Step([2.5f], 0.4f, 0.2f, 1, true, running, out _, out _);

        walking.Select(static passed => passed.Name).Should().Equal("WalkStep");
        running.Select(static passed => passed.Name).Should().Equal("RunStep");
        walking[0].Delay.Should().BeApproximately(0.1f, 1e-4f);
    }

    [Fact]
    public void ExamplesThatMoveTheCharacterBlendTheirMovesInAScope()
    {
        _builder.WithAxis("Lean")
            .WithWalk(Forward, new Vector3(0, 0, 1), mode: RootMotionMode.Animation)
            .WithWalk(Left, new Vector3(1, 0, 0), mode: RootMotionMode.Animation)
            .WithExample(Forward, 0).WithExample(Left, 1);
        BlendSpaceBinding binding = _builder.Bind();
        PoseGraphInstance instance = _builder.BuildScopeGraph();

        instance.Play("FullBody", new BlendSpacePlayable(binding));
        instance.SetParameter("Lean", 0.5f);
        instance.Update(0.5f);

        instance.RootMotion.Translation.Should().BeApproximately(new Vector3(0.25f, 0, 0.25f), 1e-3f);
        instance.RootMotion.Rotation.Should().BeApproximately(Quaternion.Identity, 1e-5f);
    }

    [Fact]
    public void AScopesPhaseIsReadAndSetWhereItsBlendSpacePlays()
    {
        _builder.WithAxis("Speed", BlendSpaceMeasure.Speed)
            .WithWalk(Walk, new Vector3(0, 0, 1.5f), frames: 31)
            .WithWalk(Run, new Vector3(0, 0, 4), frames: 16)
            .WithExample(Walk).WithExample(Run);
        BlendSpaceBinding binding = _builder.Bind();
        PoseGraphInstance instance = _builder.BuildScopeGraph();
        PoseBuffer expected = _builder.Body.CreatePose();
        PoseBuffer scratch = _builder.Body.CreatePose();
        instance.Play("FullBody", new BlendSpacePlayable(binding));
        instance.SetParameter("Speed", 2.75f);

        instance.Update(0.375f);
        float played = instance.GetPhase("FullBody");
        instance.SetPhase("FullBody", 0.25f);
        instance.Update(0);
        binding.Sample([2.75f], 0.25f, expected, scratch, []);

        played.Should().BeApproximately(0.5f, 1e-5f);
        instance.GetPhase("FullBody").Should().Be(0.25f);
        ShouldMatch(instance.Evaluate(), expected, 1e-5f);
    }

    [Fact]
    public void ABlendSpaceNodePlaysAsTheBlendSpacePlayedIntoAScope()
    {
        _builder.WithAxis("Speed", BlendSpaceMeasure.Speed)
            .WithWalk(Idle, Vector3.Zero, frames: 46)
            .WithWalk(Walk, new Vector3(0, 0, 1.5f), frames: 31)
            .WithWalk(Run, new Vector3(0, 0, 4), frames: 16)
            .WithExample(Idle).WithExample(Walk).WithExample(Run);
        BlendSpaceBinding binding = _builder.Bind();
        PoseGraphInstance scoped = _builder.BuildScopeGraph();
        PoseGraphInstance noded = _builder.BuildNodeGraph();
        scoped.Play("FullBody", new BlendSpacePlayable(binding));

        foreach (float speed in (float[])[0.4f, 2.2f, 3.1f, 6])
        {
            scoped.SetParameter("Speed", speed);
            noded.SetParameter("Speed", speed);
            scoped.Update(0.3f);
            noded.Update(0.3f);
        }

        ShouldMatch(noded.Evaluate(), scoped.Evaluate(), 1e-5f);
    }

    [Fact]
    public void AGraphFileLinksValuesToABlendSpaceNodesAxesByTheirNames()
    {
        const string Json = """
            {
              "skeleton": "Body.slskeleton",
              "nodes": [
                { "type": "parameter", "id": "speed", "name": "Pace" },
                { "type": "blendSpace", "id": "move", "blendSpace": "Test.slblend", "rate": 2 },
                { "type": "output", "id": "output" }
              ],
              "links": [
                { "from": "speed", "to": "move", "input": "Speed" },
                { "from": "move", "to": "output", "input": "Pose" }
              ]
            }
            """;
        _builder.WithAxis("Speed", BlendSpaceMeasure.Speed)
            .WithWalk(Walk, new Vector3(0, 0, 1.5f))
            .WithWalk(Run, new Vector3(0, 0, 4), frames: 16)
            .WithExample(Walk).WithExample(Run);
        PoseGraphFile file = AnimationTestFiles.ReadGraph(Json);
        PoseGraphInstance instance = new(PoseGraph.Compile(file, _builder.Body, _builder));
        BlendSpaceBinding binding = _builder.Bind();
        PoseBuffer expected = _builder.Body.CreatePose();
        PoseBuffer scratch = _builder.Body.CreatePose();

        instance.SetParameter("Pace", 2.75f);
        instance.Update(0.15f);
        binding.Sample([2.75f], 0.4f, expected, scratch, []);

        ShouldMatch(instance.Evaluate(), expected, 1e-5f);
    }

    [Fact]
    public void ABlendSpaceFileIsReadFromItsJson()
    {
        const string Json = """
            {
              "$schema": "https://flickervoid.dev/schemas/blend.json",
              "axes": [
                { "name": "Speed", "measure": "speed", "minimum": 0, "maximum": 5 },
                { "name": "Direction", "measure": "direction" }
              ],
              "examples": [
                { "clip": "Animations/Idle.slclip", "position": [0, 0] },
                { "clip": "Animations/Walk.slclip" },
                { "clip": "Animations/WalkLeft.slclip", "position": [null, 90], "rate": 1.25 }
              ],
              "faces": [[0, 1, 2]],
              "grid": [32, 16],
              "sync": "phase",
              "phases": "Foot.",
              "rootMotion": "animation"
            }
            """;
        BlendSpaceFile file = AnimationTestFiles.ReadBlendSpace(Json);

        file.Axes.Select(static axis => axis.Measure).Should().Equal(BlendSpaceMeasure.Speed, BlendSpaceMeasure.Direction);
        file.Examples.Should().HaveCount(3);
        file.Examples[1].Position.Should().BeEmpty();
        file.Examples[2].Position.Should().Equal(null, 90f);
        file.Faces.Should().ContainSingle().Which.Should().Equal(0, 1, 2);
        file.Axes[0].Maximum.Should().Be(5);
        file.Axes[1].Minimum.Should().BeNull();
        file.Examples[2].Rate.Should().Be(1.25f);
        file.Examples[0].Rate.Should().Be(1);
        file.Grid.Should().Equal(32, 16);
        file.Sync.Should().Be(BlendSpaceSync.Phase);
        file.Phases.Should().Be("Foot.");
        file.RootMotion.Should().Be(RootMotionMode.Animation);
    }

    [Fact]
    public void AValueTheFileCantHoldIsAProblemOfTheFileAndKeepsTheDefault()
    {
        AnimationReader reader = AnimationTestFiles.CreateReader();
        using MemoryStream stream = AnimationTestFiles.ToStream("""{ "axes": [ { "name": "Speed", "measure": "pace" } ], "grid": "fine" }""");

        BlendSpaceFile file = BlendSpaceFile.Read(stream, reader);

        reader.Problems.Should().Equal("Test: 'pace' is not a value of measure.", "Test: grid is a string, not a list.");
        file.Axes[0].Measure.Should().Be(BlendSpaceMeasure.None);
        file.Grid.Should().BeNull();
    }

    [Fact]
    public void AFileThatIsNotJsonSaysSo()
    {
        AnimationReader reader = AnimationTestFiles.CreateReader();
        using MemoryStream stream = AnimationTestFiles.ToStream("""{ "axes": [ """);

        Action read = () => BlendSpaceFile.Read(stream, reader);

        read.Should().Throw<InvalidDataException>().WithMessage("Test is not valid JSON*");
    }

    [Theory]
    [InlineData("NoAxes", "no axes")]
    [InlineData("FourAxes", "4 axes")]
    [InlineData("SameAxis", "axis Speed twice")]
    [InlineData("NoExamples", "no examples")]
    [InlineData("MissingClip", "Missing.slclip, which can't be found")]
    [InlineData("Unmeasured", "Idle.slclip no place on the axis Lean")]
    [InlineData("TooManyPlaces", "on 2 axes")]
    [InlineData("SamePlace", "Example1.slclip and Example2.slclip at the same place")]
    [InlineData("OneLine", "one line")]
    [InlineData("OnePlace", "every example at the same place on the axis Direction")]
    [InlineData("FaceSize", "face of 2 examples")]
    [InlineData("FaceExample", "example 3")]
    public void AFaultyBlendSpaceIsRefusedWithWhatIsWrong(string fault, string message)
    {
        _builder.WithFault(fault);

        Action build = () => _builder.Build();

        build.Should().Throw<InvalidDataException>().WithMessage($"{SpacePath}*{message}*");
    }

    private static bool Near(float actual, float expected) => MathF.Abs(actual - expected) <= 1e-4f;

    private static PoseBuffer WeightedSum(Body body, params (PoseBuffer Pose, float Weight)[] parts)
    {
        PoseBuffer output = body.CreatePose();
        PoseMath.Weigh(parts[0].Pose, parts[0].Weight, output);
        for (int part = 1; part < parts.Length; part++)
        {
            PoseMath.Accumulate(output, parts[part].Pose, parts[part].Weight);
        }

        PoseMath.NormalizeRotations(output);
        return output;
    }
}
