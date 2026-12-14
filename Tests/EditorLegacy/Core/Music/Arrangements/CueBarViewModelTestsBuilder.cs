using FlickerVoid.EditorLegacy.Core.Music;
using FlickerVoid.EditorLegacy.Core.Music.Arrangements;
using FlickerVoid.EngineLegacy.Audio.Music;
using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EditorLegacy.Core.Tests.Music.Arrangements;

/// <summary>Builds the cue bar of an arrangement and records the cues it triggers and the layers it asks for or lets go.</summary>
internal sealed class CueBarViewModelTestsBuilder
{
    public MusicArrangement Arrangement { get; } = new() { Tempo = 120 };

    public List<string> Triggered { get; } = [];

    public List<(string Layer, bool On)> Asked { get; } = [];

    public CueBarViewModelTestsBuilder WithCues(params string[] names)
    {
        foreach (string name in names)
        {
            Arrangement.Cues.Add(new MusicCue { Name = name, Bar = (Arrangement.Cues.Count * 4) + 1, Bars = 4 });
        }

        return this;
    }

    public CueBarViewModelTestsBuilder WithLayer(string name, bool onRequest)
    {
        MusicLayer layer = new() { Name = name };
        if (onRequest)
        {
            layer.Triggers.Add(new Tag($"Music.{name}"));
        }

        Arrangement.Layers.Add(layer);
        return this;
    }

    public CueBarViewModel Build() => new(Arrangement, cue => Triggered.Add(cue.Name), (layer, on) => Asked.Add((layer.Name, on)));
}
