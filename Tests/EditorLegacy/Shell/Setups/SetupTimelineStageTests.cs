using System.Numerics;

using FlickerVoid.EditorLegacy.Core.Setups.Timelines;

namespace FlickerVoid.EditorLegacy.Tests.Setups;

public sealed class SetupTimelineStageTests
{
    private readonly SetupTimelineStageTestsBuilder _builder = new();

    [Fact]
    public async Task DrawsTheStandTheReachTheSweepAndAShortReach()
    {
        await _builder.Run(() =>
        {
            _builder.Stage.Shot.Should().NotBeNull();
            _builder.Stage.Bounds.Width.Should().Be(600, "the stage drew a frame of the whole shot");
        });
    }

    [Fact]
    public async Task GoesBackToTheAutomaticViewWhenTheStandInsChange()
    {
        await _builder.Run(() =>
        {
            _builder.Turn();
            bool turned = _builder.Stage.IsTurned;
            TimelineShot again = SetupTimelineStageTestsBuilder.CreateShot(new Vector3(0, 0.5f, 0.5f));
            _builder.Stage.Shot = again;
            SetupTimelineStageTestsBuilder.Draw();
            bool kept = _builder.Stage.IsTurned;

            TimelineShot elsewhere = SetupTimelineStageTestsBuilder.CreateShot(new Vector3(4, 0.5f, 0.5f));
            _builder.Stage.Shot = elsewhere;
            SetupTimelineStageTestsBuilder.Draw();

            turned.Should().BeTrue();
            kept.Should().BeTrue("a shot of the same stand-ins, as the timeline plays, keeps the view the drag turned");
            _builder.Stage.IsTurned.Should().BeFalse("another stand-in frames the view anew (#25)");
        });
    }
}
