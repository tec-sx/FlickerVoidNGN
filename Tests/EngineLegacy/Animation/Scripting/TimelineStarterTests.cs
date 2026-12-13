using Arch.Core;

using FlickerVoid.EngineLegacy.Animation.Scripting;
using FlickerVoid.EngineLegacy.Animation.Tests.Timelines;
using FlickerVoid.EngineLegacy.Animation.Timelines;
using FlickerVoid.EngineLegacy.Cameras.Directing;
using FlickerVoid.EngineLegacy.Flow.Graphs;
using FlickerVoid.EngineLegacy.Gameplay.Tags;

using static FlickerVoid.EngineLegacy.Animation.Tests.Timelines.TimelineTestsBuilder;

namespace FlickerVoid.EngineLegacy.Animation.Tests.Scripting;

public sealed class TimelineStarterTests : IDisposable
{
    private const float Frame = 1 / 30f;

    private readonly TimelineTestsBuilder _builder = new();

    public TimelineStarterTests()
    {
        _builder.WithTimeline(Name, Timeline(PlayLane("Actor", Plays("Reach.fvclip", 0, 0.5f), Plays("Open.fvclip", 0.5f, 1)))).Build();
    }

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void ThePlayTimelineEffectPlaysOnWhoeverActsTowardWhatIsActedOn()
    {
        _builder.Apply(new PlayTimelineEffect { Timeline = Name });
        _builder.Play(Frame);

        TimelinePlay? play = _builder.System.FindTimeline(_builder.Hero);
        play.Should().NotBeNull();
        play!.Entities[1].Should().Be(_builder.Door);
        _builder.IsPlaying(_builder.Hero, "Reach.fvclip").Should().BeTrue();
    }

    [Fact]
    public void ThePlayTimelineEffectPlaysOnTheNamedCharacterTowardTheNamedEntity()
    {
        _builder.Apply(new PlayTimelineEffect { Timeline = Name, Player = "Innkeeper", Target = "Key" });
        _builder.Play(Frame);

        _builder.System.FindTimeline(_builder.Hero).Should().BeNull();
        _builder.System.FindTimeline(_builder.Innkeeper)!.Entities[1].Should().Be(_builder.Key);
    }

    [Fact]
    public void ThePlayTimelineNodeWaitsForTheTimelineToEnd()
    {
        FlowRun run = _builder.Run(new PlayTimelineNode { Timeline = Name });

        _builder.Play(Frame, 10);
        bool during = run.IsRunning;
        _builder.Play(Frame, 40);

        during.Should().BeTrue();
        run.IsRunning.Should().BeFalse();
    }

    [Fact]
    public void ThePlayTimelineNodeGoesOnWhenTheTimelineWontPlay()
    {
        FlowRun run = _builder.Run(new PlayTimelineNode { Timeline = "Use.Nothing" });

        _builder.Play(Frame);

        run.IsRunning.Should().BeFalse();
    }

    [Fact]
    public void AResumedPlayTimelineNodeWaitsForTheTimelineTheSavePlaysOn()
    {
        _builder.Start();
        _builder.Play(Frame, 10);

        FlowRun run = _builder.Resume("node0", new PlayTimelineNode { Timeline = Name });
        _builder.Play(Frame, 10);
        bool during = run.IsRunning;
        _builder.Play(Frame, 40);

        during.Should().BeTrue();
        run.IsRunning.Should().BeFalse();
        _builder.Ended.Should().ContainSingle().Which.Cut.Should().BeFalse("the resumed node doesn't play it again");
    }

    [Fact]
    public void AFinishedRunStopsWaiting()
    {
        FlowRun run = _builder.Run(new PlayTimelineNode { Timeline = Name });
        _builder.Play(Frame);

        run.Finish();
        _builder.Play(Frame, 50);

        run.IsRunning.Should().BeFalse();
        _builder.Ended.Should().ContainSingle();
    }

    [Fact]
    public void AShotPlaysItsTimelinesAsItGoesLiveAndAtItsMarkers()
    {
        ShotTimelinePlay live = new() { Player = "Innkeeper", Timeline = Name, Target = "Door" };
        ShotTimelinePlay marked = new() { Player = "Hero", Timeline = Name, Marker = new Tag("Marker.Door") };
        Entity shot = _builder.WithShot("Cutscene", live, marked);

        _builder.Send(new ShotChangedEvent(Entity.Null, shot));
        _builder.Play(Frame);
        bool heroBefore = _builder.System.FindTimeline(_builder.Hero) is not null;
        _builder.Send(new ShotMarkerEvent(shot, new Tag("Marker.Door"), 1));
        _builder.Play(Frame);

        _builder.System.FindTimeline(_builder.Innkeeper)!.Entities[1].Should().Be(_builder.Door);
        heroBefore.Should().BeFalse();
        _builder.System.FindTimeline(_builder.Hero).Should().NotBeNull();
    }
}
