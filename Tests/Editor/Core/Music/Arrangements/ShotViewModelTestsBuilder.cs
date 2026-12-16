using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using Straylight.Editor.Core.Music.Arrangements;
using Straylight.Editor.Music.Files;

namespace Straylight.Editor.Core.Tests.Music.Arrangements;

/// <summary>Builds a shot layer's header and cards, reading the shot's type as a game with audio does, and counts its edits.</summary>
internal sealed class ShotViewModelTestsBuilder
{
    private static readonly Lazy<JsonSerializerOptions> GameOptions = new(() => MusicFiles.Options);

    public MusicArrangement Arrangement { get; } = new() { Tempo = 96 };

    public int Edits { get; private set; }

    public int GainEdits { get; private set; }

    public ShotViewModel Build(string name, string sound = "Music/Bell.ogg")
    {
        MusicShot shot = new() { Name = name, Sound = sound };
        Arrangement.Shots.Add(shot);
        JsonTypeInfo type = GameOptions.Value.GetTypeInfo(typeof(MusicShot));
        return new ShotViewModel(shot, Arrangement, type, () => Edits++, gainEdited: () => GainEdits++);
    }
}
