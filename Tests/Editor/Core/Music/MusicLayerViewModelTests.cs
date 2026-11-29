using FlickerVoid.Editor.Core.Music;
using FlickerVoid.Engine.Audio.Mixing;
using FlickerVoid.Engine.Audio.Music;
using FlickerVoid.Engine.Gameplay.Conditions;
using FlickerVoid.Engine.Gameplay.Facts;
using FlickerVoid.Engine.Gameplay.Tags;

namespace FlickerVoid.Editor.Core.Tests.Music;

public sealed class MusicLayerViewModelTests
{
    [Fact]
    public void GivesTheLayerTabACardForEachGroupOfItsValues()
    {
        MusicLayerViewModelTestsBuilder builder = new();

        MusicLayerViewModel layer = builder.Build(new MusicLayer { Name = "Bass" });

        layer.Forms.Select(form => form.Title).Should().Equal("Layer", "Plays when asked for", "Timing", "Scatter", "Where");
        layer.Forms.Select(form => form.Icon).Should().Equal("Layers", "Tag", "Timer", "Scatter", "Where");
        layer.Forms[0].Fields.Select(field => field.Label).Should().Contain("Group");
        IEnumerable<string> labels = layer.Forms.SelectMany(form => form.Fields).Select(field => field.Label);
        labels.Should().NotContain(["Gain", "Bus", "Icon", "Clips", "Fills"], "the gain is set on the header and in the mixer, the bus under Routing, the icon on the panel's header, clips and fills on the timeline");
        labels.Should().OnlyHaveUniqueItems("a value is edited in one card");
    }

    [Fact]
    public void RoutesALayerToABusOrLeavesItOnTheArrangements()
    {
        MusicLayerViewModelTestsBuilder builder = new();
        MusicLayerViewModel layer = builder.Build(new MusicLayer { Name = "Rain" });

        layer.BusChoices.Should().Equal("Music", "Ambience", "Effects", "Dialogue", "Interface");
        layer.BusChoice.Should().Be("Music", "a layer goes where its arrangement goes until it is sent elsewhere");
        layer.BusText.Should().Be("to Music bus");

        layer.BusChoice = "Ambience";

        layer.Layer.Bus.Should().Be(AudioBusType.Ambience);
        layer.BusText.Should().Be("to Ambience bus");
        layer.BusChoice = "Music";
        layer.Layer.Bus.Should().BeNull("the arrangement's own bus is not written, so the layer follows it");
        layer.BusChoice = null!;
        builder.Edits.Should().Be(2, "a choice box emptied while its panel changes layers sends nothing");
    }

    [Fact]
    public void ShowsALayerWithItsOwnIconOrOneForItsKind()
    {
        MusicLayerViewModelTestsBuilder builder = new();
        MusicLayerViewModel bass = builder.Build(new MusicLayer { Name = "Bass" });
        MusicLayerViewModel dogs = builder.Build(new MusicLayer { Name = "Dogs", Scatter = "Sounds/Dog.fvsound" });
        MusicLayerViewModel drums = builder.Build(new MusicLayer { Name = "Drums", Icon = "Drum" });

        new[] { bass.Icon, dogs.Icon, drums.Icon }.Should().Equal("Clip", "Scatter", "Drum");
        bass.IconChoices.Should().Contain(["Clip", "Waveform", "Drum", "Guitar", "Piano", "Trigger", "Dog", "Wind"]);

        bass.Icon = "Guitar";
        dogs.Icon = "Scatter";

        bass.Layer.Icon.Should().Be("Guitar");
        dogs.Layer.Icon.Should().BeEmpty("the icon of its kind is not written");
        builder.Edits.Should().Be(1);
    }

    [Fact]
    public void SaysWhenALayerPlaysAndInWhichCues()
    {
        ConditionSet fromDusk = new();
        fromDusk.Conditions.Add(new FactCondition { Fact = new Tag("Time.Hour"), Compare = FactCompare.GreaterOrEqual, Value = 18 });
        MusicLayerViewModelTestsBuilder builder = new();
        builder.WithCue("Street", 1, 4).WithCue("Inn", 5, 4);

        MusicLayerViewModel bass = builder.Build(new MusicLayer { Name = "Bass", Clips = [new MusicClip { Sound = "Bass.ogg", Bar = 1, Bars = 8 }] });
        MusicLayerViewModel drums = builder.Build(new MusicLayer { Name = "Drums", Clips = [new MusicClip { Sound = "Drums.ogg", Bar = 5, Bars = 4 }] });
        MusicLayerViewModel pad = builder.Build(new MusicLayer { Name = "Pad", Clips = [new MusicClip { Sound = "Pad.ogg" }], When = fromDusk, Triggers = [new Tag("Music.Pad")] });
        MusicLayerViewModel hits = builder.Build(new MusicLayer { Name = "Hits" });
        MusicLayerViewModel dogs = builder.Build(new MusicLayer { Name = "Dogs", Scatter = "Sounds/Dog.fvsound" });
        MusicLayerViewModel[] layers = [bass, drums, pad, hits, dogs];

        layers.Select(layer => layer.PlaysIcon).Should().Equal("Always", "Always", "Tag", "Always", "Always");
        layers.Select(layer => layer.PlaysText).Should().Equal("Always", "Always", "Music.Pad", "Always", "Always");
        layers.Select(layer => layer.CuesText).Should().Equal("in every cue", "Inn", "on request", "no clips", "scattered");
    }

    [Fact]
    public void ChangesItsGainInDecibelsWithoutAnEditThatStartsTheMusicAgain()
    {
        MusicLayerViewModelTestsBuilder builder = new();
        MusicLayerViewModel layer = builder.Build(new MusicLayer { Name = "Bass", Gain = 1 });

        layer.GainDb = -6;

        layer.Layer.Gain.Should().BeApproximately(0.5012f, 0.001f);
        layer.GainText.Should().Be("-6.0");
        builder.GainEdits.Should().Be(1);
        builder.Edits.Should().Be(0, "a fader moves the level of what plays, it does not start it again");
    }
}
