using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

using FlickerVoid.EditorLegacy.Controls;
using FlickerVoid.EditorLegacy.Controls.Mix;
using FlickerVoid.EditorLegacy.Controls.Timelines;
using FlickerVoid.EditorLegacy.Core.Music;
using FlickerVoid.EditorLegacy.Core.Music.Arrangements;
using FlickerVoid.EditorLegacy.Core.Timelines;
using FlickerVoid.EditorLegacy.Music;

namespace FlickerVoid.EditorLegacy.Tests.Music;

public sealed class MusicEditorViewTests
{
    private const double Precision = 1e-6;

    private readonly MusicEditorViewTestsBuilder _builder = new();

    [Fact]
    public async Task ShowsAHeaderBesideEachLaneWithTheFillsHeaderUnderItsLayer()
    {
        await _builder.Run(() =>
        {
            List<LaneHeader> headers = [.. _builder.FindAll<LaneHeader>().Where(header => header.IsVisible)];
            TimelineLanes lanes = _builder.Find<TimelineLanes>("Lanes");
            List<TimelineRow> rows = [.. _builder.Editor.Timeline.GetRows().Where(row => row.Lane != _builder.Editor.Arrangement.AddLane && row.Lane != _builder.Editor.Arrangement.AddShotLane)];

            headers.Select(header => header.Title).Should().Equal("Bass", "Drums", "fills", "Pad", "KeyFound");
            headers.Select(header => header.IsSub).Should().Equal(false, false, true, false, false);
            for (int index = 0; index < headers.Count; index++)
            {
                double top = MusicEditorViewTestsBuilder.PlaceOf(headers[index], lanes).Y;
                top.Should().BeApproximately(rows[index].Top, Precision, "a header lines up with its lane");
                headers[index].Bounds.Height.Should().BeApproximately(rows[index].Lane.Height, Precision);
            }
        });
    }

    [Fact]
    public async Task PutsAddLayerUnderTheLayersAndAddShotLayerUnderTheShotLayers()
    {
        await _builder.Run(() =>
        {
            Button add = _builder.FindAll<Button>().First(button => button.Name == "AddLayerButton" && button.IsEffectivelyVisible);
            TimelineLanes lanes = _builder.Find<TimelineLanes>("Lanes");
            ItemsControl headers = _builder.Find<ItemsControl>("LaneHeaders");
            TimelineRow row = _builder.Editor.Timeline.GetRows().First(each => each.Lane == _builder.Editor.Arrangement.AddLane);

            double top = MusicEditorViewTestsBuilder.PlaceOf(add, lanes).Y;
            top.Should().BeInRange(row.Top, row.Bottom - add.Bounds.Height, "the button sits in its own row of the lanes");
            _builder.Editor.Timeline.GetRows()[^1].Lane.Should().BeSameAs(_builder.Editor.Arrangement.AddShotLane);
            Button addShot = _builder.FindAll<Button>().First(button => button.Name == "AddShotLayerButton" && button.IsEffectivelyVisible);
            TimelineRow shotRow = _builder.Editor.Timeline.GetRows()[^1];
            double shotTop = MusicEditorViewTestsBuilder.PlaceOf(addShot, lanes).Y;
            shotTop.Should().BeInRange(shotRow.Top, shotRow.Bottom - addShot.Bounds.Height);
            ((Visual)add.Parent!).GetVisualDescendants().OfType<TextBlock>().Select(text => text.Text).Should().Equal("Add layer");
            headers.Bounds.Width.Should().BeGreaterThan(0);

            _builder.Click(addShot, new Point(10, 8));
            _builder.Arrangement.Shots.Select(shot => shot.Name).Should().Equal("KeyFound", "Shot 2");
            add = _builder.FindAll<Button>().First(button => button.Name == "AddLayerButton" && button.IsEffectivelyVisible);
            _builder.Click(add, new Point(10, 8));
            _builder.Arrangement.Layers.Select(layer => layer.Name).Should().Equal("Bass", "Drums", "Pad", "Layer 4");
        });
    }

    [Fact]
    public async Task MovesTheCursorByTheHandleInTheSecondsOverTheRulerAndDragsTheViewWithTheMiddleButton()
    {
        await _builder.Run(() =>
        {
            TimeRuler ruler = _builder.Find<TimeRuler>("Ruler");
            TimelineLanes lanes = _builder.Find<TimelineLanes>("Lanes");
            TimeRange range = _builder.Editor.Timeline.Range;
            ruler.Bounds.Height.Should().Be(TimeRuler.DefaultHeight + TimeRuler.SecondsHeight);

            double x = range.ToX(3);
            _builder.Drag(ruler, new Point(range.ToX(1), 6), new Point(x, 6));
            _builder.Editor.Timeline.Cursor.Should().BeApproximately(3, Precision, "dragging in the seconds moves the cursor, never makes a cue");
            _builder.Editor.Timeline.Regions.Should().HaveCount(2);

            range.Show(4, 12);
            _builder.MiddleDrag(lanes, new Point(300, 30), new Point(300 + range.ToX(6) - range.ToX(4), 30));
            range.MinTime.Should().BeApproximately(2, Precision, "the view follows the pointer two bars to the right");
        });
    }

    [Fact]
    public async Task MovesALayerDraggedByItsHeaderAndScalesTheRowsWithCtrlAndTheWheel()
    {
        await _builder.Run(() =>
        {
            ItemsControl headers = _builder.Find<ItemsControl>("LaneHeaders");
            TimelineLanes lanes = _builder.Find<TimelineLanes>("Lanes");

            _builder.Drag(headers, new Point(120, 14), new Point(120, 260));

            _builder.Arrangement.Layers.Select(layer => layer.Name).Should().Equal("Drums", "Pad", "Bass");
            _builder.Find<Border>("LayerDropLine").IsVisible.Should().BeFalse();
            double before = _builder.Editor.Rows[0].Height;
            _builder.Wheel(lanes, new Point(300, 30), 2, RawInputModifiers.Control);
            _builder.Editor.Rows[0].Height.Should().BeGreaterThan(before);
            _builder.Wheel(headers, new Point(120, 30), -30, RawInputModifiers.Control);
            _builder.Editor.Rows[0].Height.Should().Be(ArrangementTimeline.MinLaneHeight);
        });
    }

    [Fact]
    public async Task TurnsScatterOnFromItsSwitchShowingItsValuesAndARegionOnTheLane()
    {
        await _builder.Run(() =>
        {
            _builder.Editor.SelectLayer(_builder.Editor.Layers[2]);
            MusicEditorViewTestsBuilder.Settle();
            PanelCard card = _builder.FindSide<PanelCard>("ScatterCard");
            card.Summary.Should().Be("Off");
            card.IsExpanded = true;
            MusicEditorViewTestsBuilder.Settle();
            ToggleSwitch scatter = _builder.FindSide<ToggleSwitch>("ScatterSwitch");

            scatter.IsChecked = true;
            MusicEditorViewTestsBuilder.Settle();

            _builder.Arrangement.Layers[2].Scatters.Should().BeTrue("the Pad layer has no loops, so nothing is asked");
            card.IsExpanded.Should().BeTrue();
            card.Summary.Should().Be("On · 0 sounds");
            _builder.Editor.Timeline.Lanes[2].Items.Should().ContainSingle().Which.Label.Should().Be("Pad");
        });
    }

    [Fact]
    public async Task MakesAnEmptyClipOnADoubleClickAndOpensTheLanesMenuOnARightClick()
    {
        await _builder.Run(() =>
        {
            TimelineLanes lanes = _builder.Find<TimelineLanes>("Lanes");
            TimelineRow drums = _builder.Editor.Timeline.GetRows()[1];
            TimeRange range = _builder.Editor.Timeline.Range;
            Point free = new(range.ToX(2.1), drums.Top + 40);

            _builder.DoubleClick(lanes, free);

            EngineLegacy.Audio.Music.MusicClip made = _builder.Arrangement.Layers[1].Clips.Should().ContainSingle().Subject;
            (made.Sound, made.Bar, made.Bars).Should().Be(("", 3.0, 1.0));
            _builder.RightClick(lanes, new Point(range.ToX(2.5), drums.Top + 40));
            _builder.View.ShownMenu!.Items.OfType<MenuItem>().Select(item => (item.Header, item.InputGesture?.ToString())).Should().Equal(
                ("Remove this section", "X"),
                ("Remove the whole loop", "Ctrl+X"));
            _builder.View.ShownMenu.Hide();

            _builder.RightClick(lanes, new Point(range.ToX(6), drums.Top + 40));
            _builder.View.ShownMenu!.Items.OfType<MenuItem>().Select(item => item.Header).Should().StartWith(["Add an empty clip here"]);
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
            _builder.Arrangement.Layers[0].Group.Name.Should().Be("Sound.Bass", "the side column's fields never carry one layer's group to another");
            _builder.Arrangement.Layers[1].Group.IsValid.Should().BeFalse();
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
    public async Task GivesEachShotLayerAStripWithoutMuteOrSolo()
    {
        await _builder.Run(() =>
        {
            ChannelStrip strip = _builder.FindAll<ChannelStrip>().First(each => each.Title == "KeyFound");

            strip.ShowsMuteSolo.Should().BeFalse();
            strip.GainText.Should().Be("0.0");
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

    [Fact]
    public async Task OpensTheSoundsOfAClipsGroupFromItsTriangleAndStepsThroughThemWithTheWheel()
    {
        await _builder.Run(() =>
        {
            TimelineLanes lanes = _builder.Find<TimelineLanes>("Lanes");
            TimelineRow bass = _builder.Editor.Timeline.GetRows()[0];
            double right = Math.Round(_builder.Editor.Timeline.Range.ToX(16));
            Point triangle = new(right - 1 - (ClipPainter.ChoicesWidth / 2), bass.Top + ClipPainter.Inset + (ClipPainter.TitleHeight / 2));

            _builder.Wheel(lanes, triangle, -1);
            _builder.Arrangement.Layers[0].Clips[0].Sound.Should().Be("BassWalk.wav", "a notch down over the triangle swaps to the next sound");

            _builder.Click(lanes, triangle);

            ClipChoicesView shown = _builder.View.ShownChoices!;
            ClipChoicesViewModel choices = (ClipChoicesViewModel)shown.DataContext!;
            choices.Choices.Select(choice => (choice.Name, choice.IsCurrent)).Should().Equal(("Bass", false), ("BassWalk", true));
            choices.Title.Should().Be("Bass");
        });
    }

    [Fact]
    public async Task ShowsAPillPerGroupOverTheSoundsAndListsOnlyAGroupsSoundsWhenItsPillIsClicked()
    {
        await _builder.Run(() =>
        {
            ItemsControl pills = _builder.FindSide<ItemsControl>("Pills");
            ListBox sounds = _builder.FindSide<ListBox>("SoundsBox");
            _builder.Editor.SoundList.Pills.Select(pill => (pill.Name, pill.Count)).Should().Equal(("All", 2), ("Bass", 2));
            _builder.Sounds.Add("Pad.wav");
            _builder.Editor.SoundList.Refresh();
            MusicEditorViewTestsBuilder.Settle();
            sounds.ItemCount.Should().Be(3);

            Button bass = PillButtons(pills)[1];
            _builder.Click(bass, new Point(8, 8));

            sounds.Items.OfType<SoundItem>().Select(item => (item.Name, item.Group)).Should().Equal(("Bass", "Bass"), ("BassWalk", "Bass"));
            PillButtons(pills)[1].Classes.Should().Contain("selected");
        });
    }

    [Fact]
    public async Task OpensTheSoundsMenuOnTheSoundsPickedWithARightClick()
    {
        await _builder.Run(() =>
        {
            ListBox sounds = _builder.FindSide<ListBox>("SoundsBox");
            Control first = sounds.ContainerFromIndex(0)!;
            Control row = sounds.ContainerFromIndex(1)!;
            _builder.Click(first, new Point(20, 8));
            _builder.Move(row, new Point(20, 8));
            _builder.Move(row, new Point(60, 12));
            sounds.SelectedItems!.Add(sounds.Items[1]);
            MusicEditorViewTestsBuilder.Settle();

            _builder.RightClick(row, new Point(20, 8));

            MenuFlyout menu = (MenuFlyout)sounds.ContextFlyout!;
            menu.IsOpen.Should().BeTrue();
            menu.Items.OfType<MenuItem>().Select(item => item.Header).Should().StartWith(["2 sounds", "Play", "Put on the layer", "Set group"], "a right-click keeps the sounds picked, and moving over the list after a click starts no drag");
            menu.Hide();
        });
    }

    private static List<Button> PillButtons(ItemsControl pills)
    {
        return [.. pills.GetRealizedContainers().Select(container => container.GetVisualDescendants().OfType<Button>().First())];
    }

    [Fact]
    public async Task ShowsAShotLayersCardsInTheLayerTabWhenItsHeaderIsClicked()
    {
        await _builder.Run(() =>
        {
            LaneHeader header = _builder.FindAll<LaneHeader>().Single(each => each.Title == "KeyFound");
            header.Note.Should().BeNull();

            _builder.Click(header, new Point(40, 10));

            _builder.Editor.SelectedShot!.Title.Should().Be("KeyFound");
            _builder.FindSide<DockPanel>("ShotCards").IsEffectivelyVisible.Should().BeTrue();
            header.IsSelected.Should().BeTrue();
            _builder.Side.GetVisualDescendants().OfType<PanelCard>().Where(card => card.IsEffectivelyVisible).Select(card => card.Header).Should().Equal("Shot", "Triggered by", "Routing");
        });
    }

    [Fact]
    public async Task DrawsAShotLayersBlocksOnItsLane()
    {
        await _builder.Run(() =>
        {
            TimelineLane lane = _builder.Editor.Timeline.Lanes.Single(each => each.Name == "KeyFound");

            TimelineItem block = lane.Items.Should().ContainSingle().Subject;

            (block.Kind, block.Start, block.Label).Should().Be((TimelineKinds.Shot, 2.0, (string?)null));
        });
    }

    [Fact]
    public async Task CollapsesALaneToItsNameOverAThinMeterFromItsHeader()
    {
        await _builder.Run(() =>
        {
            LaneHeader bass = _builder.FindAll<LaneHeader>().First(each => each.Title == "Bass");
            Button fold = bass.GetVisualDescendants().OfType<Button>().First(button => button.Classes.Contains("fold"));

            _builder.Click(fold, new Point(6, 6));
            MusicEditorViewTestsBuilder.Settle();

            LaneHeader collapsed = _builder.FindAll<LaneHeader>().First(each => each.Title == "Bass");
            collapsed.Bounds.Height.Should().BeApproximately(ArrangementTimeline.CollapsedHeight, Precision);
            collapsed.Content.Should().BeNull();
            Panel row = (Panel)collapsed.Parent!;
            row.Children.OfType<LevelMeter>().Should().Contain(meter => meter.IsVisible);
            _builder.Editor.Timeline.Lanes[0].Height.Should().Be(ArrangementTimeline.CollapsedHeight);
        });
    }
}
