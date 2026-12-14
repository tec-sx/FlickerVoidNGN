using System.Text.Json;

using FlickerVoid.EditorLegacy.Core.Setups;
using FlickerVoid.EditorLegacy.Core.Setups.Live;

namespace FlickerVoid.EditorLegacy.Core.Tests.Setups.Live;

public sealed class SetupLiveViewModelTests
{
    private readonly SetupLiveViewModelTestsBuilder _builder = new();

    [Fact]
    public void ListsTheCharactersPlayingTheSetupAndGoesLiveOnTheFirst()
    {
        SetupLiveViewModel live = _builder.Build();

        live.Characters.Select(static character => character.Name).Should().Equal("Protagonist", "Innkeeper");
        live.Character!.Name.Should().Be("Protagonist");
        live.IsLive.Should().BeFalse();
        live.CanGoLive.Should().BeTrue();
    }

    [Fact]
    public void PlaysTheLevelAndMarksTheStateItsTimeAndTheVariationPlayed()
    {
        SetupLiveViewModel live = _builder.Build();
        live.IsLive = true;
        _builder.Show("Protagonist", "Move", "Locomotion_Lantern", 2.4f, 1.84f);

        live.Tick(0.1f);

        _builder.Characters.Played.Should().Be(0.1f);
        SetupStateNode move = _builder.States.Find("Move")!;
        move.IsLive.Should().BeTrue();
        move.LiveTime.Should().Be("2.4 s");
        move.Rows.Single(static row => row.IsLive).Name.Should().Be("Locomotion_Lantern");
        _builder.States.Find("Idle")!.IsLive.Should().BeFalse();
        _builder.Parameters.Rows[0].Value.Should().Be(1.84f);
        _builder.Statuses[^1].Should().Be("Live: Protagonist in Move, Locomotion_Lantern");
    }

    [Fact]
    public void TheStatesTimeStartsAgainWithEachLoopOfWhatItPlays()
    {
        SetupLiveViewModel live = _builder.Build();
        live.IsLive = true;
        SetupStateNode move = _builder.States.Find("Move")!;

        _builder.ShowAt("Protagonist", "Move", "Locomotion_Lantern", 2.0f, 0.8f, 0);
        live.Tick(0.1f);
        string before = move.LiveTime;
        _builder.ShowAt("Protagonist", "Move", "Locomotion_Lantern", 2.3f, 0.1f, 0);
        live.Tick(0.1f);
        _builder.ShowAt("Protagonist", "Move", "Locomotion_Lantern", 2.5f, 0.3f, 0);
        live.Tick(0.1f);

        before.Should().Be("2.0 s");
        move.LiveTime.Should().Be("0.2 s");
        move.LiveStateTime.Should().Be("2.5 s");
    }

    [Fact]
    public void LightsTheArrowBeingBlendedFromTheStateOrGroupLeft()
    {
        SetupLiveViewModel live = _builder.Build();
        live.IsLive = true;
        live.Tick(0.1f);

        _builder.Show("Protagonist", "Talk", "Talk", 0.1f, 0, blending: true);
        live.Tick(0.1f);

        SetupArrow lit = _builder.States.Arrows.Single(static arrow => arrow.IsLive);
        lit.Transition.From.Should().Be("Ground");
        lit.Transition.To.Should().Be("Talk");

        _builder.Show("Protagonist", "Talk", "Talk", 0.4f, 0);
        live.Tick(0.1f);
        _builder.States.Arrows.Should().NotContain(static arrow => arrow.IsLive);
    }

    [Fact]
    public void HoldsWhatTheDockSetsAndLetsGoWhenItLeavesLive()
    {
        SetupLiveViewModel live = _builder.Build();
        live.IsLive = true;
        live.Tick(0.1f);

        _builder.Parameters.Rows[0].Value = 2;
        _builder.Parameters.AddTag("Carry.Lantern");

        _builder.Characters.Mocked.Should().Equal(new Dictionary<string, float> { ["Move.Speed"] = 2 });
        _builder.Characters.MockedTags.Should().Equal("Carry.Lantern");
        _builder.Parameters.Rows[0].IsMocked.Should().BeTrue();
        _builder.Parameters.Free(_builder.Parameters.Rows[0]);
        _builder.Characters.Mocked.Should().BeEmpty();

        live.IsLive = false;

        _builder.Characters.Cleared.Should().Be(1);
        _builder.States.States.Should().NotContain(static state => state.IsLive);
        _builder.Parameters.Rows[0].IsLive.Should().BeFalse();
        _builder.Parameters.MockedTags.Should().BeEmpty();
    }

    [Fact]
    public void PausingHoldsTheCharacterAndTheRecording()
    {
        SetupLiveViewModel live = _builder.Build();
        live.IsLive = true;
        live.Tick(0.1f);

        live.IsPaused = true;
        live.Tick(0.1f);

        _builder.Characters.Played.Should().Be(0.1f);
        live.Replay.Frames.Should().HaveCount(1);
    }

    [Fact]
    public void ReplaysTheLastSecondsFrameByFrame()
    {
        SetupLiveViewModel live = _builder.Build();
        live.IsLive = true;
        live.Keeps = 1;
        for (int frame = 0; frame < 20; frame++)
        {
            string state = frame < 15 ? "Idle" : "Move";
            _builder.Show("Protagonist", state, state, 0.1f, frame < 15 ? 0 : 2);
            live.Tick(0.1f);
        }

        live.Replay.Frames.Should().HaveCount(11);
        live.ReplayAgo = -0.8f;

        live.IsPaused.Should().BeTrue();
        _builder.States.Find("Idle")!.IsLive.Should().BeTrue();
        _builder.Parameters.Rows[0].Value.Should().Be(0);
        live.ReplayText.Should().Be("-0.80 s");
        live.FrameText.Should().Be("frame 3 of 11");
        _builder.Statuses[^1].Should().Be("Replay: 0.80 s ago, Protagonist in Idle, Idle");

        live.StepForward();
        live.StepForward();
        live.StepForward();
        _builder.States.Find("Idle")!.IsLive.Should().BeTrue();
        live.StepForward();
        _builder.States.Find("Move")!.IsLive.Should().BeTrue();
        live.ToEnd();
        live.ReplayAgo.Should().Be(0);
    }

    [Fact]
    public void LaysTheReplayOutAsMachineTagAndCurveLanes()
    {
        SetupLiveViewModel live = _builder.Build();
        live.IsLive = true;
        for (int frame = 0; frame < 10; frame++)
        {
            string state = frame < 4 ? "Idle" : "Move";
            string playing = frame < 4 ? "Idle" : "Locomotion_Lantern";
            string[] tags = frame < 2 ? [] : ["Carry.Lantern"];
            _builder.Show("Protagonist", state, playing, 0.1f, frame < 4 ? 0 : 1.5f, false, tags);
            live.Tick(0.25f);
        }

        IReadOnlyList<ReplayLane> lanes = ReplayLanes.Build(live.Replay, live.Shown);

        lanes.Select(static lane => (lane.Kind, lane.Title, lane.Note)).Should().Equal(
            (ReplayLaneKind.Machine, "FullBody", "Move"), (ReplayLaneKind.Tags, "Tags", "1"), (ReplayLaneKind.Curve, "Move.Speed", "1.5"));
        lanes[0].Segments.Select(static segment => (segment.From, segment.To, segment.Text)).Should().Equal(
            (-2.25f, -1.25f, "Idle · Idle"), (-1.25f, 0f, "Move · Locomotion_Lantern"));
        lanes[1].Segments.Should().ContainSingle().Which.From.Should().Be(-1.75f);
        lanes[2].Points.Should().HaveCount(10);
        lanes[2].Highest.Should().Be(1.5f);
    }

    [Fact]
    public void NamesAFilePlayedStraightByItsNameAndLeavesOutWhatNothingPlays()
    {
        SetupLiveViewModel live = _builder.Build();
        live.IsLive = true;
        _builder.Show("Protagonist", "Move", "Animations/Fox/Move.fvblend", 0.1f, 1.5f);
        live.Tick(0.25f);
        _builder.Statuses[^1].Should().Be("Live: Protagonist in Move, Move");

        _builder.Show("Protagonist", "Idle", "", 0.1f, 0);
        live.Tick(0.25f);

        _builder.Statuses[^1].Should().Be("Live: Protagonist in Idle");
        IReadOnlyList<ReplayLane> lanes = ReplayLanes.Build(live.Replay, live.Shown);
        lanes[0].Segments.Select(static segment => segment.Text).Should().Equal("Move · Move", "Idle");
    }

    [Fact]
    public void PreviewsAPlayedFileOnTheSetupsSkeletonUntilLive()
    {
        SetupLiveViewModel live = _builder.Build();

        live.PreviewPlayed("Idle_Wary", "Characters/Idle/Idle_Wary.fvclip", "Characters/Humanoid.fvskeleton");
        live.Tick(0.25f);
        live.Tick(0.25f);

        live.ShowsPose.Should().BeTrue();
        live.PreviewTitle.Should().Be("Idle_Wary");
        live.Pose.Should().NotBeNull();
        _builder.Characters.Sampled.Select(static sample => sample.Time).Should().Equal(0, 0.25f, 0.5f);
        _builder.Characters.Sampled.Should().OnlyContain(static sample => sample.Skeleton == "Characters/Humanoid.fvskeleton");

        live.IsLive = true;
        live.Tick(0.1f);
        live.PreviewTitle.Should().Be("Protagonist");
        _builder.Characters.Sampled.Should().HaveCount(3);

        live.IsLive = false;
        live.PreviewPlayed("", "", "");
        live.ShowsPose.Should().BeFalse();
        live.Pose.Should().BeNull();
    }

    [Fact]
    public void SavesTheKeptFramesAsJson()
    {
        SetupLiveViewModel live = _builder.Build();
        live.IsLive = true;
        live.Tick(0.1f);
        live.Tick(0.1f);
        string folder = Path.Combine(Path.GetTempPath(), $"replays-{Guid.NewGuid():N}");

        string path = live.SaveReplay(folder, new DateTime(2026, 12, 5, 14, 30, 0));

        Path.GetFileName(path).Should().Be("Humanoid Protagonist 2026-12-05 143000.json");
        using JsonDocument saved = JsonDocument.Parse(File.ReadAllText(path));
        JsonElement frames = saved.RootElement.GetProperty("frames");
        frames.GetArrayLength().Should().Be(2);
        frames[1].GetProperty("machines").GetProperty("FullBody").GetProperty("state").GetString().Should().Be("Idle");
        Directory.Delete(folder, true);
    }

    [Fact]
    public void InspectsTheGraphOfTheCharacterShownOnlyWhileLiveAndAsked()
    {
        SetupLiveViewModel live = _builder.Build();

        live.InspectsGraph = true;
        live.WatchedNode = "Additive";
        _builder.Characters.Inspected.Should().Be((false, (string?)null));
        live.IsLive = true;
        _builder.Characters.Inspected.Should().Be((true, "Additive"));
        live.InspectsGraph = false;
        _builder.Characters.Inspected.Should().Be((false, (string?)null));
        live.InspectsGraph = true;
        live.IsLive = false;

        _builder.Characters.Inspected.Should().Be((false, (string?)null));
    }

    [Fact]
    public void TellsWhatTheViewDescribesInTheStatusLine()
    {
        SetupLiveViewModel live = _builder.Build();
        live.IsLive = true;
        _builder.Show("Protagonist", "Move", "Locomotion_Lantern", 2.4f, 1.84f);
        live.Describe = static _ => ", Feet: left locked";

        live.Tick(0.1f);

        _builder.Statuses[^1].Should().Be("Live: Protagonist, Feet: left locked");
    }
}
