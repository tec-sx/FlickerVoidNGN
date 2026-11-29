using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;

using FlickerVoid.Editor.Controls;
using FlickerVoid.Editor.Controls.Mix;
using FlickerVoid.Editor.Controls.Timelines;
using FlickerVoid.Editor.Core.Music;
using FlickerVoid.Editor.Core.Music.Arrangements;
using FlickerVoid.Editor.Core.Timelines;

namespace FlickerVoid.Editor.Tests.Music;

public sealed class MusicEditorViewTests
{
    private const double Precision = 1e-6;

    private readonly MusicEditorViewTestsBuilder _builder = new();

    [Fact]
    public async Task ShowsAHeaderBesideEachLaneWithTheFillsHeaderUnderItsLayer()
    {
        await _builder.Run(() =>
        {
            List<LaneHeader> headers = [.. _builder.FindAll<LaneHeader>()];
            TimelineLanes lanes = _builder.Find<TimelineLanes>("Lanes");
            IReadOnlyList<TimelineRow> rows = _builder.Editor.Timeline.GetRows();

            headers.Select(header => header.Title).Should().Equal("Bass", "Drums", "fills", "Pad");
            headers.Select(header => header.IsSub).Should().Equal(false, false, true, false);
            for (int index = 0; index < headers.Count; index++)
            {
                double top = MusicEditorViewTestsBuilder.PlaceOf(headers[index], lanes).Y;
                top.Should().BeApproximately(rows[index].Top, Precision, "a header lines up with its lane");
                headers[index].Bounds.Height.Should().BeApproximately(rows[index].Lane.Height, Precision);
            }
        });
    }

    [Fact]
    public async Task DrawsTheCuesBandsOverEveryLaneFromUnderTheRuler()
    {
        await _builder.Run(() =>
        {
            TimeRuler ruler = _builder.Find<TimeRuler>("Ruler");
            TimelineLanes lanes = _builder.Find<TimelineLanes>("Lanes");
            TimelineOverlay overlay = _builder.Find<TimelineOverlay>("Overlay");

            MusicEditorViewTestsBuilder.PlaceOf(overlay, ruler).Y.Should().BeApproximately(ruler.Bounds.Height, Precision);
            MusicEditorViewTestsBuilder.PlaceOf(overlay, lanes).X.Should().BeApproximately(0, Precision, "the bands line up with the lanes' bars");
            overlay.Bounds.Width.Should().BeApproximately(lanes.Bounds.Width, Precision);
            overlay.Bounds.Height.Should().BeGreaterThanOrEqualTo(lanes.Bounds.Height, "a band runs from the top of the lanes to the bottom");
            _builder.Editor.Timeline.Regions.Select(region => region.Name).Should().Equal("Street", "Inn");
        });
    }

    [Fact]
    public async Task ShowsATriggerPerCueAndAToggleForEachLayerOnRequest()
    {
        await _builder.Run(() =>
        {
            List<TriggerButton> buttons = [.. _builder.FindAll<TriggerButton>()];

            buttons.Select(button => button.Content).Should().Equal("Street", "Inn", "Pad");
            buttons.Select(button => button.Key).Should().Equal("1", "2", null);
            _builder.Editor.Arrangement.ShowPlaying(new CuePlayState("Street", "Inn", 3));
            _builder.Editor.CueBar.Show(new CuePlayState("Street", "Inn", 3));
            MusicEditorViewTestsBuilder.Settle();
            buttons[0].State.Should().Be(RegionState.Live);
            buttons[1].State.Should().Be(RegionState.Queued);
            buttons[1].Note.Should().Be("queued · in 3 bars");
            _builder.Editor.Timeline.Regions[1].State.Should().Be(RegionState.Queued, "the band pulses as the button does");
        });
    }

    [Fact]
    public async Task TriggersACueByItsNumberOnlyWhileTheLanesHaveFocus()
    {
        await _builder.Run(() =>
        {
            TimelineLanes lanes = _builder.Find<TimelineLanes>("Lanes");
            List<TextBox> fields = [.. _builder.FindAll<TextBox>()];

            fields[0].Focus();
            _builder.Press(PhysicalKey.Digit2);
            _builder.Editor.Timeline.Cursor.Should().Be(0, "a number typed in a field is the field's");

            lanes.Focus();
            _builder.Press(PhysicalKey.Digit2);
            _builder.Editor.Transport.Status.Should().Be("Nothing can be played here.", "the editor has no preview to play Inn through");
            _builder.Editor.Timeline.Cursor.Should().Be(8, "triggering a cue while stopped starts at its first bar");
        });
    }

    [Fact]
    public async Task PicksALayerByItsHeader()
    {
        await _builder.Run(() =>
        {
            LaneHeader drums = _builder.FindAll<LaneHeader>()[1];

            _builder.Click(drums, new Point(60, 10));

            _builder.Editor.SelectedLayer!.Title.Should().Be("Drums");
            drums.IsSelected.Should().BeTrue();
            _builder.FindAll<LaneHeader>()[0].IsSelected.Should().BeFalse();
        });
    }

    [Fact]
    public async Task DragsTheDocksHeightByItsTopLine()
    {
        await _builder.Run(() =>
        {
            HeightGrip grip = _builder.Find<HeightGrip>("DockGrip");

            _builder.Drag(grip, new Point(400, 3), new Point(400, -47));

            _builder.Editor.DockHeight.Should().Be(MusicEditorViewModel.DefaultDockHeight + 50);
            _builder.Find<Border>("Dock").Bounds.Height.Should().Be(MusicEditorViewModel.DefaultDockHeight + 50);
        });
    }

    [Fact]
    public async Task FadesTheStripsOfLayersNotHeardAndNotTheOthers()
    {
        await _builder.Run(() =>
        {
            _builder.Editor.Layers[0].IsSounding = true;
            MusicEditorViewTestsBuilder.Settle();

            List<ChannelStrip> strips = [.. _builder.FindAll<ChannelStrip>()];
            strips[0].Opacity.Should().Be(1);
            strips[1].Opacity.Should().Be(0.55);
        });
    }

    [Fact]
    public async Task SetsTheMastersLimiterFromTheTabBesideTheMixer()
    {
        await _builder.Run(() =>
        {
            _builder.Editor.Mixer.SideTab = 0;
            MusicEditorViewTestsBuilder.Settle();
            GainBar input = _builder.Find<GainBar>("LimiterInputBar");
            GainBar output = _builder.Find<GainBar>("LimiterCeilingBar");
            output.Decibels.Should().BeApproximately(-0.1, Precision, "the output starts a tenth of a decibel under full scale");
            double middle = input.Bounds.Height / 2;

            _builder.Drag(output, new Point(5, middle), new Point(output.Bounds.Width + 40, middle));
            _builder.Drag(input, new Point(5, middle), new Point(input.Bounds.Width * 0.75, middle));

            _builder.Editor.Mixer.LimiterCeiling.Should().Be(0, "the output never goes over full scale");
            _builder.Editor.Mixer.LimiterInput.Should().Be(12);
            _builder.Editor.Mixer.SideTab = 1;
            MusicEditorViewTestsBuilder.Settle();
            output.IsEffectivelyVisible.Should().BeFalse("the mix states are the other tab");
        });
    }
}
