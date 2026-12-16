using System;
using System.Collections.Generic;

using Straylight.Editor.Core.Music;
using Straylight.Editor.Music.Files;
using Straylight.Engine.Managers.Sound;

namespace Straylight.Editor.Core.Tests.Music;

[Collection(Straylight.Editor.Tests.GameCollection.Name)]
public sealed class MusicPreviewTests : IDisposable
{
    private readonly MusicPreviewTestsBuilder _builder = new MusicPreviewTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void PlaysTheArrangementAsTheEditorHoldsItThroughTheGamesMusic()
    {
        _builder.WithLayer("Bass");
        MusicPreview preview = _builder.Build();

        preview.Music.Preview("Music/Street.slmusic", _builder.Arrangement, 1);
        MusicPreviewTestsBuilder.Run(preview, 10);

        IReadOnlyList<MusicStackEntry> stack = preview.Music.GetStack(AudioBusType.Music);
        stack.Should().ContainSingle().Which.Arrangement.Should().Be("Music/Street.slmusic");
        preview.Music.IsLayerOn("Bass", AudioBusType.Music).Should().BeTrue();
        preview.Music.Problem.Should().BeEmpty();
        preview.Problem.Should().BeEmpty("no device was asked for");
    }

    [Fact]
    public void AsksForALayerByItsTagByName()
    {
        _builder.WithLayer("Bass").WithLayer("Pad", "Music.Pad");
        MusicPreview preview = _builder.Build();
        preview.Music.IgnoreConditions = false;
        preview.Music.Preview("Music/Street.slmusic", _builder.Arrangement, 1);
        MusicPreviewTestsBuilder.Run(preview, 2);
        preview.Music.IsLayerOn("Pad", AudioBusType.Music).Should().BeFalse("nothing asks for it");

        preview.Music.Ask(new Tag("Music.Pad"));
        MusicPreviewTestsBuilder.Run(preview, 70);

        preview.Music.IsLayerOn("Pad", AudioBusType.Music).Should().BeTrue();
    }

    [Fact]
    public void PlaysASoundFileOnceAndStopsIt()
    {
        MusicPreview preview = _builder.Build();

        int sound = preview.PlayOnce("Loop.wav");
        MusicPreviewTestsBuilder.Run(preview, 2);

        sound.Should().NotBe(0);
        preview.IsPlaying(sound).Should().BeTrue();
        preview.Stop(sound);
        MusicPreviewTestsBuilder.Run(preview, 10);
        preview.IsPlaying(sound).Should().BeFalse();
        preview.PlayOnce("Missing.wav").Should().Be(0);
    }

    [Fact]
    public void MetersTheBusesSinceTheyWereLastTaken()
    {
        _builder.WithLayer("Bass");
        MusicPreview preview = _builder.Build();
        preview.Music.Preview("Music/Street.slmusic", _builder.Arrangement, 1);

        MusicPreviewTestsBuilder.Run(preview, 30);
        SoundMeters meters = preview.TakeMeters();

        meters.BusPeaks[(int)AudioBusType.Music].Should().BeGreaterThan(0.1f);
        preview.Music.GetLayerLevel("Bass", AudioBusType.Music, meters).Should().BeGreaterThan(0.1f);
        preview.TakeMeters().BusPeaks[(int)AudioBusType.Music].Should().Be(0, "nothing ran since they were taken");
    }
}
