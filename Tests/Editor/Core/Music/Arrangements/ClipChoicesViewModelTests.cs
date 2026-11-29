using FlickerVoid.Editor.Core.Music.Arrangements;
using FlickerVoid.Engine.Audio.Music;
using FlickerVoid.Engine.Gameplay.Tags;

namespace FlickerVoid.Editor.Core.Tests.Music.Arrangements;

public sealed class ClipChoicesViewModelTests
{
    [Fact]
    public void ListsTheLayersGroupWithEachSoundsLengthAgainstTheClip()
    {
        ClipChoicesViewModelTestsBuilder builder = new();
        builder.InGroup("Music/BassDrop.wav", 8).InGroup("Music/BassWalk.wav", 4).InGroup("Music/BassBreak.wav", 2).InGroup("Music/BassLoop.wav", 4);
        MusicClip clip = builder.WithClip("Music/BassLoop.wav", 1, 4);

        ClipChoicesViewModel choices = builder.Build(clip);

        choices.Title.Should().Be("Bass");
        choices.Note.Should().Be("the layer's group · 4 sounds");
        choices.Choices.Select(choice => (choice.Name, choice.LengthText, choice.IsCurrent, choice.IsCut)).Should().Equal(
            [
                ("BassLoop", "4 bars", true, false),
                ("BassWalk", "4 bars", false, false),
                ("BassBreak", "2 bars · twice", false, false),
                ("BassDrop", "8 bars · cut to 4", false, true),
            ],
            "the sounds that fit the clip come first, then those it repeats, then those it cuts");
        choices.Hint.Should().Be("Picking one swaps this clip only. The layer's group is set in the Layer tab; sounds join a group in the Sounds list.");
    }

    [Fact]
    public void PickingASoundSwapsThatClipOnly()
    {
        ClipChoicesViewModelTestsBuilder builder = new();
        builder.InGroup("Music/BassLoop.wav", 4).InGroup("Music/BassWalk.wav", 4);
        MusicClip first = builder.WithClip("Music/BassLoop.wav", 1, 4);
        MusicClip second = builder.WithClip("Music/BassLoop.wav", 5, 4);
        ClipChoicesViewModel choices = builder.Build(first);

        choices.Pick(choices.Choices[1]);

        first.Sound.Should().Be("Music/BassWalk.wav");
        second.Sound.Should().Be("Music/BassLoop.wav");
        first.Bars.Should().Be(4);
        builder.Edits.Should().Be(1);
    }

    [Fact]
    public void TheWheelStepsThroughTheGroupAndStopsAtItsEnds()
    {
        ClipChoicesViewModelTestsBuilder builder = new();
        builder.InGroup("Music/BassLoop.wav", 4).InGroup("Music/BassWalk.wav", 4);
        MusicClip clip = builder.WithClip("Music/BassLoop.wav", 1, 4);
        ClipChoicesViewModel choices = builder.Build(clip);

        choices.Step(-1);
        clip.Sound.Should().Be("Music/BassLoop.wav");
        choices.Step(1);
        clip.Sound.Should().Be("Music/BassWalk.wav");
        choices.Step(1);
        clip.Sound.Should().Be("Music/BassWalk.wav");
        builder.Edits.Should().Be(1);
    }

    [Fact]
    public void AGroupOfOneSoundStillOpensWithAHintToAddMore()
    {
        ClipChoicesViewModelTestsBuilder builder = new();
        builder.InGroup("Music/BassLoop.wav", 4);
        MusicClip clip = builder.WithClip("Music/BassLoop.wav", 1, 4);

        ClipChoicesViewModel choices = builder.Build(clip);

        choices.Choices.Should().ContainSingle();
        choices.Hint.Should().Be("Bass holds only this sound: add more to it in the Sounds list to swap between them.");
    }

    [Fact]
    public void ALayerWithoutAGroupOffersToSetOne()
    {
        ClipChoicesViewModelTestsBuilder builder = new();
        builder.InGroup("Music/BassLoop.wav", 4);
        builder.Layer.Group = Tag.None;
        MusicClip clip = builder.WithClip("Music/BassLoop.wav", 1, 4);

        ClipChoicesViewModel choices = builder.Build(clip);

        choices.HasGroup.Should().BeFalse();
        choices.Choices.Should().BeEmpty();
        choices.Title.Should().Be("No sound group");
        choices.Hint.Should().Be("Set a group for this layer, and its clips list the group's sounds here to swap between.");
    }
}
