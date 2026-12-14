using FlickerVoid.EditorLegacy.Core.Music;
using FlickerVoid.EditorLegacy.Core.Music.Arrangements;
using FlickerVoid.EditorLegacy.Core.Timelines;
using FlickerVoid.EngineLegacy.Audio.Music;

namespace FlickerVoid.EditorLegacy.Core.Tests.Music.Arrangements;

public sealed class CueBarViewModelTests
{
    private readonly CueBarViewModelTestsBuilder _builder = new();

    [Fact]
    public void ShowsAnIdleButtonPerCueWithItsKey()
    {
        CueBarViewModel bar = _builder.WithCues("Street", "Inn").Build();

        bar.Cues.Select(cue => (cue.Name, cue.Key, cue.State)).Should().Equal(("Street", "1", RegionState.Idle), ("Inn", "2", RegionState.Idle));
        bar.HasCues.Should().BeTrue();
    }

    [Fact]
    public void ShowsTheCueHeardLoopingAndTheQueuedOneWithTheBarsLeft()
    {
        CueBarViewModel bar = _builder.WithCues("Street", "Inn", "Chase").Build();

        bar.Show(new CuePlayState("Street", "Inn", 2.2));

        bar.Cues.Select(cue => (cue.State, cue.Note)).Should().Equal(
            (RegionState.Live, "looping"),
            (RegionState.Queued, "queued · in 3 bars"),
            (RegionState.Idle, null));
        bar.Show(new CuePlayState("Street", "Inn", 0.6));
        bar.Cues[1].Note.Should().Be("queued · next bar");
    }

    [Fact]
    public void TriggersACueByItsButtonOrItsNumberKey()
    {
        CueBarViewModel bar = _builder.WithCues("Street", "Inn").Build();

        bar.Press(bar.Cues[1]);
        bool first = bar.PressKey(1);
        bool none = bar.PressKey(3);

        _builder.Triggered.Should().Equal("Inn", "Street");
        first.Should().BeTrue();
        none.Should().BeFalse();
    }

    [Fact]
    public void CancelsAQueuedChangeWhenItsButtonIsPressedAgain()
    {
        CueBarViewModel bar = _builder.WithCues("Street", "Inn").Build();
        bar.Show(new CuePlayState("Street", "Inn", 1));

        bar.Press(bar.Cues[1]);

        _builder.Triggered.Should().Equal("Street");
    }

    [Fact]
    public void ShowsNothingWithoutCues()
    {
        CueBarViewModel bar = _builder.Build();

        bar.HasCues.Should().BeFalse();
        bar.Cues.Should().BeEmpty();
    }

    [Fact]
    public void AsksForALayerOnRequestAndLetsItGoAndKeepsItAskedThroughARefresh()
    {
        CueBarViewModel bar = _builder.WithLayer("Bass", onRequest: false).WithLayer("Dusk pad", onRequest: true).Build();
        LayerToggleViewModel pad = bar.Layers.Should().ContainSingle().Subject;

        pad.Note.Should().Be("off");
        bar.Toggle(pad);
        bar.Refresh();
        bar.Layers[0].IsOn.Should().BeTrue();
        bar.Toggle(bar.Layers[0]);

        _builder.Asked.Should().Equal(("Dusk pad", true), ("Dusk pad", false));
    }
}
