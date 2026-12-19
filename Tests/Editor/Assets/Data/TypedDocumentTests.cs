using System;

using Straylight.Editor.Assets.Data;
using Straylight.Editor.Music.Files;
using Straylight.Engine.Managers.Sound;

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
    public void ReadsASoundAsTheGameDoesAndKeepsWhatOnlyTheEditorWrites()
    {
        _files.WithFile(Bell, "{ \"$schema\": \"../.schemas/sound.schema.json\", \"clips\": [ \"Audio/Bell.ogg\" ], \"bus\": \"music\", \"volume\": 0.8, \"group\": \"Sound.Bells\" }");
        UnsavedContent content = _files.Build();

        TypedDocument document = TypedDocument.Open(content, Bell)!;
        SoundFile sound = (SoundFile)document.Asset;
        sound.Pitch = 1.5f;
        document.Hold();
        content.Save(Bell);

        sound.Clips.Should().Equal("Audio/Bell.ogg");
        sound.Bus.Should().Be(AudioBusType.Music);
        sound.Volume.Should().Be(0.8f);
        string file = _files.ReadFile(Bell);
        file.IndexOf("$schema", StringComparison.Ordinal).Should().BeLessThan(file.IndexOf("clips", StringComparison.Ordinal), "the schema comes first");
        file.Should().Contain("\"pitch\": 1.5").And.Contain("\"group\": \"Sound.Bells\"").And.Contain("\"bus\": \"music\"");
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
