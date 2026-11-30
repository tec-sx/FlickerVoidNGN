using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using FlickerVoid.Editor.Core.Music.Arrangements;
using FlickerVoid.Engine.Audio.Music;
using FlickerVoid.Engine.Audio.Serialization;
using FlickerVoid.Engine.Runtime.Loop;

using Microsoft.Extensions.Logging.Abstractions;

namespace FlickerVoid.Editor.Core.Tests.Music.Arrangements;

/// <summary>Builds a shot's row of the Shots card, reading the shot's type as a game with audio does, and records its edits, firings and removals.</summary>
internal sealed class ShotViewModelTestsBuilder
{
    private static readonly Lazy<JsonSerializerOptions> GameOptions = new(() =>
    {
        Game game = new(NullLoggerFactory.Instance);
        game.Data.AddResolver(AudioJsonContext.Default);
        return game.Data.Options;
    });

    public MusicArrangement Arrangement { get; } = new() { Tempo = 96 };

    public List<string> Fired { get; } = [];

    public List<string> Removed { get; } = [];

    public int Edits { get; private set; }

    public ShotViewModel Build(string name, string sound = "Music/Bell.ogg")
    {
        MusicShot shot = new() { Name = name, Sound = sound };
        Arrangement.Shots.Add(shot);
        JsonTypeInfo type = GameOptions.Value.GetTypeInfo(typeof(MusicShot));
        return new ShotViewModel(shot, Arrangement, type, () => Edits++, each => Fired.Add(each.Name), each => Removed.Add(each.Name));
    }
}
