using FlickerVoid.EditorLegacy.Core.Music;
using FlickerVoid.EngineLegacy.Audio.Mixing;
using FlickerVoid.EngineLegacy.Audio.Music;
using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Gameplay.Facts;
using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EditorLegacy.Core.Tests.Music;

public sealed class MusicLayerViewModelTests
{
    [Fact]
    public void GivesTheLayerTabItsTriggersAndACardForEachGroupOfItsOtherValues()
    {
        MusicLayerViewModelTestsBuilder builder = new();

        MusicLayerViewModel layer = builder.Build(new MusicLayer { Name = "Bass" });

        layer.Triggers.Fields.Select(field => field.Label).Should().Equal("Triggers");
        layer.Forms.Select(form => form.Title).Should().Equal("Plays only when", "Timing");
        layer.Forms.Select(form => form.Icon).Should().Equal("Branch", "Timer");
        IEnumerable<string> labels = layer.Forms.Append(layer.ScatterForm).SelectMany(form => form.Fields).Select(field => field.Label);
        labels.Should().NotContain(["Name", "Group", "Fill Group", "Triggers", "Gain", "Bus", "Icon", "Clips", "Fills", "Scatters"], "the name, the groups, the triggers and the scatter switch have their own cards, the gain is set on the header and in the mixer, the bus under Routing, the icon on the panel's header, clips and fills on the timeline");
        labels.Should().OnlyHaveUniqueItems("a value is edited in one card");
        layer.PlaysWhenText.Should().Be("No tags: the layer plays in every cue it has clips in.");
    }

    [Fact]
    public void ShowsTheScatterValuesWithTheSeedOnlyForARandomOrder()
    {
        MusicLayerViewModelTestsBuilder builder = new();
        MusicLayerViewModel dogs = builder.Build(new MusicLayer { Name = "Dogs", Scatters = true, ScatterSounds = ["Sounds/Dog.fvsound"] });

        IEnumerable<string> random = dogs.ScatterForm.Fields.Select(field => field.Label).ToList();
        dogs.Layer.ScatterOrder = MusicScatterOrder.PingPong;
        dogs.Refresh(builder.Arrangement);
        IEnumerable<string> pingPong = dogs.ScatterForm.Fields.Select(field => field.Label).ToList();

        random.Should().Equal("Scatter Sounds", "Scatter Order", "Scatter Seed", "Every Min", "Every Max", "Near Distance", "Far Distance");
        pingPong.Should().NotContain("Scatter Seed");
        dogs.ScatterText.Should().Be("Every 10 to 30 s one of its 1 sound plays 5 to 15 m away, back and forth, inside the regions on its lane.");
    }

    [Fact]
    public async Task TurningScatterOnOverLoopsAsksFirstAndTakesTheLoopsAway()
    {
        MusicLayerViewModelTestsBuilder builder = new();
        MusicLayerViewModel bass = builder.Build(new MusicLayer { Name = "Bass", Clips = [new MusicClip { Sound = "Bass.ogg", Bar = 1, Bars = 8 }] });
        List<int> asked = [];
        bool answer = false;
        bass.ConfirmScatter = loops =>
        {
            asked.Add(loops);
            return Task.FromResult(answer);
        };

        MusicClip whole = new() { Bar = 1, Bars = 24 };
        bass.WholeRegion = () => whole;

        await bass.SetScatters(true);
        bass.Layer.Scatters.Should().BeFalse("the answer was no");
        bass.Layer.Clips.Should().ContainSingle();
        answer = true;
        await bass.SetScatters(true);

        asked.Should().Equal(1, 1);
        bass.Layer.Scatters.Should().BeTrue();
        bass.Layer.Clips.Should().Equal(whole);
        bass.Scatters.Should().BeTrue();
        builder.Edits.Should().Be(1);
        await bass.SetScatters(false);
        asked.Should().HaveCount(2, "turning it off over its regions asks nothing");
        bass.Layer.Scatters.Should().BeFalse();
        bass.Layer.Clips.Should().BeEmpty("its regions go with the scatter");
    }

    [Fact]
    public void RenamesTheLayerTrimmedAndRefusesNoName()
    {
        MusicLayerViewModelTestsBuilder builder = new();
        MusicLayerViewModel layer = builder.Build(new MusicLayer { Name = "Bass" });

        layer.Name = " Low bass ";
        layer.Name = " ";

        layer.Layer.Name.Should().Be("Low bass");
        builder.Edits.Should().Be(1);
    }

    [Fact]
    public void PicksTheGroupsItsClipsAndFillsComeFrom()
    {
        MusicLayerViewModelTestsBuilder builder = new();
        builder.Groups.WithGroups("Sound.Bass", "Sound.Drums").WithFile("Music/BassLoop.ogg").WithFile("Music/BassWalk.ogg");
        MusicLayer bass = new() { Name = "Bass", Clips = [new MusicClip { Sound = "Music/BassLoop.ogg" }, new MusicClip { Sound = "Music/BassWalk.ogg" }] };
        MusicLayerViewModel layer = builder.Build(bass);
        builder.SoundGroups.SetGroup(["Music/BassLoop.ogg", "Music/BassWalk.ogg"], new Tag("Sound.Bass"));
        int changed = 0;
        layer.GroupChanged += _ => changed++;

        layer.GroupChoices.Should().Equal("No group", "Bass", "Drums");
        layer.GroupChoice.Should().Be("No group");
        layer.GroupChoice = "Bass";

        bass.Group.Should().Be(new Tag("Sound.Bass"));
        changed.Should().Be(1);
        builder.Edits.Should().Be(1);
        layer.GroupText.Should().Be("Every clip on this layer picks its sound from the group: the triangle on a clip lists them. 2 sounds, 2 clips.");
        layer.GroupChoice = "No group";
        bass.Group.IsValid.Should().BeFalse();
        layer.GroupText.Should().Be("Pick a group, and the triangle on each clip lists its sounds to swap between.");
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
        MusicLayerViewModel dogs = builder.Build(new MusicLayer { Name = "Dogs", Scatters = true, ScatterSounds = ["Sounds/Dog.fvsound"] });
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
        MusicLayerViewModel dogs = builder.Build(new MusicLayer { Name = "Dogs", Scatters = true, ScatterSounds = ["Sounds/Dog.fvsound"] });
        MusicLayerViewModel hats = builder.Build(new MusicLayer { Name = "Hats", Triggers = [new Tag("Music.Hats")] });
        MusicLayerViewModel[] layers = [bass, drums, pad, hits, dogs, hats];

        layers.Select(layer => layer.PlaysIcon).Should().Equal("Always", "Always", "Clock", "Always", "Always", "Tag");
        layers.Select(layer => layer.PlaysText).Should().Equal("Always", "Always", "From 18:00", "Always", "Always", "Music.Hats");
        layers.Select(layer => layer.CuesText).Should().Equal("in every cue", "Inn", "on request", "no clips", "scattered", "on request");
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
