using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using FlickerVoid.EditorLegacy.Core.Music;
using FlickerVoid.EditorLegacy.Core.Music.Arrangements;
using FlickerVoid.EngineLegacy.Audio.Music;
using FlickerVoid.EngineLegacy.Audio.Serialization;
using FlickerVoid.EngineLegacy.Runtime.Loop;

using Microsoft.Extensions.Logging.Abstractions;

namespace FlickerVoid.EditorLegacy.Core.Tests.Music.Arrangements;

/// <summary>Builds the Cue tab of a cue of the Street arrangement, with the scene's music areas, and records the edits, triggers and removals it makes.</summary>
internal sealed class CueViewModelTestsBuilder
{
    private static readonly Lazy<JsonSerializerOptions> GameOptions = new(() =>
    {
        Game game = new(NullLoggerFactory.Instance);
        game.Data.AddResolver(AudioJsonContext.Default);
        return game.Data.Options;
    });

    public MusicArrangement Arrangement { get; } = new() { Tempo = 96 };

    public List<MusicAreaAsks> Areas { get; } = [];

    public List<string> Triggered { get; } = [];

    public List<string> Removed { get; } = [];

    public int Edits { get; private set; }

    public CueViewModelTestsBuilder WithCue(string name, double bar, double bars, params string[] triggers)
    {
        Arrangement.Cues.Add(new MusicCue { Name = name, Bar = bar, Bars = bars, Triggers = [.. triggers.Select(tag => new EngineLegacy.Gameplay.Tags.Tag(tag))] });
        return this;
    }

    public CueViewModelTestsBuilder WithClip(string layer, double bar, double bars)
    {
        Find(layer).Clips.Add(new MusicClip { Sound = $"{layer}.wav", Bar = bar, Bars = bars });
        return this;
    }

    public CueViewModelTestsBuilder WithFill(string layer, string cue, MusicFillKind kind, string sound)
    {
        Find(layer).Fills.Add(new MusicFill { Cue = cue, Kind = kind, Sound = sound });
        return this;
    }

    public CueViewModel Build(string cue)
    {
        MusicCue found = Arrangement.Cues.First(each => each.Name == cue);
        JsonTypeInfo cueType = GameOptions.Value.GetTypeInfo(typeof(MusicCue));
        return new CueViewModel(found, Arrangement, "Street", cueType, () => Edits++, each => Triggered.Add(each.Name), Remove, Areas);
    }

    private MusicLayer Find(string layer)
    {
        MusicLayer? found = Arrangement.Layers.FirstOrDefault(each => each.Name == layer);
        if (found is null)
        {
            found = new MusicLayer { Name = layer };
            Arrangement.Layers.Add(found);
        }

        return found;
    }

    private Task Remove(MusicCue cue)
    {
        Removed.Add(cue.Name);
        return Task.CompletedTask;
    }
}
