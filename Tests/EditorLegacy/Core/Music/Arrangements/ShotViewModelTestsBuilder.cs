using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using FlickerVoid.EditorLegacy.Core.Music.Arrangements;
using FlickerVoid.EngineLegacy.Audio.Music;
using FlickerVoid.EngineLegacy.Audio.Serialization;
using FlickerVoid.EngineLegacy.Runtime.Loop;

using Microsoft.Extensions.Logging.Abstractions;

namespace FlickerVoid.EditorLegacy.Core.Tests.Music.Arrangements;

/// <summary>Builds a shot layer's header and cards, reading the shot's type as a game with audio does, and counts its edits.</summary>
internal sealed class ShotViewModelTestsBuilder
{
    private static readonly Lazy<JsonSerializerOptions> GameOptions = new(() =>
    {
        Game game = new(NullLoggerFactory.Instance);
        game.Data.AddResolver(AudioJsonContext.Default);
        return game.Data.Options;
    });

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
