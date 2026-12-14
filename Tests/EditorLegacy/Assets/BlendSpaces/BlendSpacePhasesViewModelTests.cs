using System.Numerics;

using FlickerVoid.EditorLegacy.Assets.BlendSpaces;
using FlickerVoid.EditorLegacy.Core.Timelines;

namespace FlickerVoid.EditorLegacy.Assets.Tests.BlendSpaces;

public sealed class BlendSpacePhasesViewModelTests : IDisposable
{
    private readonly BlendSpaceToolViewModelTestsBuilder _builder = new();

    [Fact]
    public void TheLanesShowTheExamplesWeighingAtTheCursorWithTheirFootstepsOnThePhase()
    {
        BlendSpaceToolViewModel space = _builder.WithLocomotion().Open();

        space.Cursor = new Vector2(0, 1.4f);
        BlendSpacePhasesViewModel phases = space.PhaseDock;

        phases.Timeline.Lanes.Select(static lane => lane.Name).Should().Equal("Walk", "Locomotion");
        phases.Timeline.Lanes[0].Detail.Should().Be("×1.00  1.00");
        phases.Timeline.Lanes[1].Detail.Should().Be("1.00 s");
        phases.CycleText.Should().Be("cycle 1.00 s");
        List<TimelineItem> steps = [.. phases.Timeline.Lanes[0].Items];
        steps.Select(static step => (step.Label, step.Start, step.Length)).Should().Equal(("Left", 0.0, 0.5), ("Right", 0.5, 0.5));
        space.Cursor = new Vector2(0, 3);
        space.PhaseDock.Timeline.Lanes.Select(static lane => lane.Name).Should().Equal("Walk", "Run", "Locomotion");
    }

    [Fact]
    public void PlayingMovesThePhaseOnAtTheSpeedOverTheCycle()
    {
        BlendSpaceToolViewModel space = _builder.WithLocomotion().Open();
        BlendSpacePhasesViewModel phases = space.PhaseDock;

        phases.TogglePlay();
        phases.Tick(TimeSpan.FromSeconds(0.25));
        double quarter = phases.Phase;
        phases.Speed = 2;
        phases.Tick(TimeSpan.FromSeconds(0.25));
        phases.Tick(TimeSpan.FromSeconds(0.5));
        double wrapped = phases.Phase;
        phases.Stop();

        quarter.Should().BeApproximately(0.25, 1e-6);
        wrapped.Should().BeApproximately(0.75, 1e-6);
        phases.Phase.Should().Be(0);
        phases.IsPlaying.Should().BeFalse();
        phases.MoveTo(0.4);
        phases.Phase.Should().Be(0.4);
        phases.PositionText.Should().Be("0.40");
    }

    [Fact]
    public void UnsyncedThePhaseGoesOnInSecondsPastTheCycleAndTheRulerShowsWhereItIsInIt()
    {
        BlendSpaceToolViewModel space = _builder.WithLocomotion().Open();
        BlendSpacePhasesViewModel phases = space.PhaseDock;
        phases.MoveTo(0.5);

        space.SyncIndex = 2;
        double switched = phases.Phase;
        phases.TogglePlay();
        phases.Tick(TimeSpan.FromSeconds(1.25));

        switched.Should().Be(0, "a phase is not seconds");
        phases.Phase.Should().BeApproximately(1.25, 1e-6, "each clip plays on its own time, so the seconds do not come round with the longest");
        phases.Timeline.Playhead.Should().BeApproximately(0.25, 1e-6);
        phases.Timeline.Lanes[^1].Detail.Should().Be("1.00 s");
    }

    public void Dispose() => _builder.Dispose();
}
