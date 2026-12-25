using System;

using Straylight.Editor.Assets.Data;
using Straylight.Editor.Music.Files;
using Straylight.Engine.Sound;

namespace Straylight.Editor.Assets.Tests.Data;

public sealed class TypedDocumentTests : IDisposable
{
    private const string Bell = "Audio/Bell.slsound";
    private const string Mix = "Audio/Mix.slmix";

    private readonly UnsavedContentTestsBuilder _files = new UnsavedContentTestsBuilder();

    public void Dispose()
    {
        _files.Dispose();
    }

    [Fact]
    public void ReadsASoundAsTheGameDoesAndPutsOnlyWhatIsEditedInItsFile()
    {
        const string file = "{ \"$schema\": \"../.schemas/sound.schema.json\", \"clips\": [ \"Audio/Bell.ogg\" ], \"bus\": \"music\", \"volume\": 0.80, /* far */ \"near\": 1, \"group\": \"Sound.Bells\" }";
        _files.WithFile(Bell, file);
        UnsavedContent content = _files.Build();

        TypedDocument document = TypedDocument.Open(content, Bell)!;
        SoundFile sound = (SoundFile)document.Asset;
        sound.Pitch = 1.5f;
        document.Hold();
        content.Save(Bell);

        sound.Clips.Should().Equal("Audio/Bell.ogg");
        sound.Bus.Should().Be(AudioBusType.Music);
        sound.Volume.Should().Be(0.8f);
        _files.ReadFile(Bell).Should().Be(file.Replace("0.80,", "0.80, \"pitch\": 1.5,"));
    }

    [Fact]
    public void ReadsAMixOfStates()
    {
        _files.WithFile(Mix, "{ \"states\": [ { \"name\": \"Mix.Talking\", \"fade\": 0.4, \"ducks\": [ { \"bus\": \"music\", \"gain\": 0.5 } ] } ] }");
        UnsavedContent content = _files.Build();

        TypedDocument document = TypedDocument.Open(content, Mix)!;

        MixSet mix = (MixSet)document.Asset;
        mix.States.Should().ContainSingle().Which.Ducks.Should().ContainSingle().Which.Gain.Should().Be(0.5f);
    }

    [Fact]
    public void KnowsOnlyTheFilesItHasATypeFor()
    {
        UnsavedContent content = _files.Build();

        TypedDocument.Open(content, "Items/Ale.sldata").Should().BeNull();
    }
}
