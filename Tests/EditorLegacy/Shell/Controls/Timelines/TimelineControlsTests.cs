using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;

using FlickerVoid.EditorLegacy.Controls.Timelines;
using FlickerVoid.EditorLegacy.Core.Timelines;

namespace FlickerVoid.EditorLegacy.Tests.Controls.Timelines;

public sealed class TimelineControlsTests
{
    private const double Precision = 1e-6;

    private readonly TimelineControlsTestsBuilder _builder = new();

    [Fact]
    public async Task DrawsTheRulerAndLanesAtTheDesignsMeasures()
    {
        await _builder.Run(() =>
        {
            _builder.Ruler.Bounds.Height.Should().Be(24);
            _builder.Lanes.Bounds.Height.Should().Be(TimelineLane.DefaultHeight + TimelineLane.SubHeight, "the lanes are as tall as their rows");
            _builder.Timeline.Range.Width.Should().Be(640, "the controls give the shared range their width");
        });
    }

    [Fact]
    public async Task ScrubsTheCursorFromTheRuler()
    {
        await _builder.Run(() =>
        {
            _builder.Click(_builder.Ruler, new Point(130, 12));

            _builder.Timeline.Cursor.Should().BeApproximately(3, Precision, "130 px is bar 3.25 on 40 px a bar, snapped to the bar as beats are too close to draw");
        });
    }

    [Fact]
    public async Task DrawsANewRegionAlongTheRuler()
    {
        await _builder.Run(() =>
        {
            _builder.Drag(_builder.Ruler, new Point(80, 12), new Point(240, 12));

            _builder.Editor.Changes.Should().Equal(new TimelineChange(TimelineChangeKind.CreateRegion, null, null, 2, 4));
        });
    }

    [Fact]
    public async Task MovesAClipDraggedOnItsLane()
    {
        await _builder.Run(() =>
        {
            _builder.Drag(_builder.Lanes, new Point(150, 40), new Point(190, 40));

            _builder.Clip.IsSelected.Should().BeTrue();
            _builder.Editor.Changes[^1].Should().Be(new TimelineChange(TimelineChangeKind.MoveItem, _builder.Clip, null, 3, 4));
            _builder.Editor.Completions.Should().Be(1);
        });
    }

    [Fact]
    public async Task MovesFreelyWithAltHeld()
    {
        await _builder.Run(() =>
        {
            _builder.Drag(_builder.Lanes, new Point(150, 40), new Point(155, 40), RawInputModifiers.Alt);

            _builder.Editor.Changes[^1].Start.Should().BeApproximately(2.125, Precision);
        });
    }

    [Fact]
    public async Task SetsTheCursorOnlyWhenWhatIsUnderThePointerChanges()
    {
        await _builder.Run(() =>
        {
            Func<int> changes = TimelineControlsTestsBuilder.CountCursorChanges(_builder.Lanes);

            _builder.Move(_builder.Lanes, new Point(150, 40));
            _builder.Move(_builder.Lanes, new Point(160, 40));
            _builder.Move(_builder.Lanes, new Point(170, 40));
            Cursor? overClip = _builder.Lanes.Cursor;
            _builder.Move(_builder.Lanes, new Point(400, 40));

            overClip.Should().NotBeSameAs(Cursor.Default, "the clip can be moved");
            _builder.Lanes.Cursor.Should().BeSameAs(Cursor.Default);
            changes().Should().Be(2, "the window sets the system's cursor on each change, so moving over the same thing changes nothing");
        });
    }

    [Fact]
    public async Task ShowsAnItemsWarningAsItsTooltip()
    {
        await _builder.Run(() =>
        {
            _builder.Clip.Warning = "Door has no Handle, so the clip goes to its Reach.";

            _builder.Move(_builder.Lanes, new Point(150, 40));
            object? overClip = ToolTip.GetTip(_builder.Lanes);
            _builder.Move(_builder.Lanes, new Point(400, 40));

            overClip.Should().Be(_builder.Clip.Warning, "rule R15: a warning's colour is never the only signal");
            ToolTip.GetTip(_builder.Lanes).Should().BeNull();
        });
    }

    [Fact]
    public async Task ZoomsWithTheWheelAboutThePointer()
    {
        await _builder.Run(() =>
        {
            _builder.Wheel(_builder.Lanes, new Point(320, 40), 2);

            _builder.Timeline.Range.Span.Should().BeLessThan(16);
            _builder.Timeline.Range.ToTime(320).Should().BeApproximately(8, Precision);
        });
    }

    [Fact]
    public async Task PansWithShiftAndTheWheel()
    {
        await _builder.Run(() =>
        {
            _builder.Wheel(_builder.Lanes, new Point(320, 40), -1, RawInputModifiers.Shift);

            _builder.Timeline.Range.Span.Should().BeApproximately(16, Precision);
            _builder.Timeline.Range.MinTime.Should().BeApproximately(TimelineInput.PanPerNotch / 40, Precision);
        });
    }

    [Theory]
    [InlineData(RawInputModifiers.Control)]
    [InlineData(RawInputModifiers.Alt)]
    public async Task LeavesTheWheelWithControlOrAltToTheControlAround(RawInputModifiers modifiers)
    {
        await _builder.Run(() =>
        {
            _builder.Wheel(_builder.Lanes, new Point(320, 40), 2, modifiers);

            _builder.Timeline.Range.Span.Should().BeApproximately(16, Precision);
            _builder.Timeline.Range.MinTime.Should().Be(0);
        });
    }

    [Theory]
    [InlineData(KeyModifiers.None, 0, 1, TimelineWheel.ZoomTime)]
    [InlineData(KeyModifiers.Control, 0, 1, TimelineWheel.ScaleLanes)]
    [InlineData(KeyModifiers.Shift, 0, 1, TimelineWheel.Pan)]
    [InlineData(KeyModifiers.Alt, 0, 1, TimelineWheel.Scroll)]
    [InlineData(KeyModifiers.None, 1, 0.2, TimelineWheel.Pan)]
    public void ReadsTheWheelAlikeOnEveryTimeline(KeyModifiers keys, double sideways, double down, TimelineWheel expected)
    {
        Vector delta = new(sideways, down);

        TimelineWheel wheel = TimelineInput.Read(keys, delta);

        wheel.Should().Be(expected);
    }

    [Fact]
    public async Task LetsThePointerThroughTheOverlay()
    {
        await _builder.Run(() =>
        {
            _builder.Overlay.IsHitTestVisible.Should().BeFalse();
        });
    }

    [Fact]
    public async Task DrawsItsKindsWithTheKitsPainters()
    {
        await _builder.Run(() =>
        {
            TimelinePainters.Find(TimelineKinds.Clip).Should().BeOfType<ClipPainter>();
            TimelinePainters.Find(TimelineKinds.Fill).Should().BeOfType<FillPainter>();
            TimelinePainters.Find(TimelineKinds.Key).Should().BeOfType<KeyPainter>();
            TimelinePainters.Find(TimelineKinds.Marker).Should().BeOfType<MarkerPainter>();
            TimelinePainters.Find(TimelineKinds.Shot).Should().BeOfType<ShotPainter>();
            TimelinePainters.Find("unknown").Should().BeOfType<ClipPainter>("a kind nobody registered is drawn as a clip");
        });
    }

    [Fact]
    public void PutsAShotInItsRowOfTheLaneInsideTheInsets()
    {
        Rect span = new(10, 100, 80, 40);
        TimelineItem alone = new() { Kind = TimelineKinds.Shot, Start = 0, Length = 1 };
        TimelineItem third = new() { Kind = TimelineKinds.Shot, Start = 0, Length = 1, Row = 2, Rows = 3 };

        ShotPainter.FindBody(alone, span).Should().Be(new Rect(10, 105, 79, 30));
        ShotPainter.FindBody(third, span).Should().Be(new Rect(10, 105 + (2 * (26.0 / 3 + 2)), 79, 26.0 / 3));
    }

    [Fact]
    public async Task DrawsOnlyWhatShowsThePlayheadWhileItMoves()
    {
        await _builder.Run(() =>
        {
            TimelineControlsTestsBuilder.Draw();
            int lanes = _builder.Lanes.Draws;
            int overlay = _builder.Overlay.Draws;

            for (int frame = 1; frame <= 5; frame++)
            {
                _builder.Timeline.Playhead = frame * 0.5;
                TimelineControlsTestsBuilder.Draw();
            }

            _builder.Lanes.Draws.Should().Be(lanes, "the lanes don't show the playhead");
            _builder.Lanes.IsMeasureValid.Should().BeTrue();
            _builder.Overlay.Draws.Should().BeGreaterThan(overlay, "the overlay draws the playhead's line");
        });
    }

    [Fact]
    public async Task RepaintsWithoutLayingTheLanesOut()
    {
        await _builder.Run(() =>
        {
            TimelineControlsTestsBuilder.Draw();
            int lanes = _builder.Lanes.Draws;

            _builder.Timeline.Repaint();

            _builder.Lanes.IsMeasureValid.Should().BeTrue();
            TimelineControlsTestsBuilder.Draw();
            _builder.Lanes.Draws.Should().BeGreaterThan(lanes);
        });
    }
}
