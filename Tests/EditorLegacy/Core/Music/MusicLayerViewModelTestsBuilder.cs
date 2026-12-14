using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using FlickerVoid.EditorLegacy.Core.Music;
using FlickerVoid.EngineLegacy.Audio.Mixing;
using FlickerVoid.EngineLegacy.Audio.Music;
using FlickerVoid.EngineLegacy.Audio.Serialization;
using FlickerVoid.EngineLegacy.Runtime.Loop;

using Microsoft.Extensions.Logging.Abstractions;

namespace FlickerVoid.EditorLegacy.Core.Tests.Music;

/// <summary>Builds a layer's view model in an arrangement at 96 BPM on the Music bus, reading its types as a game with audio does, and counts the edits.</summary>
internal sealed class MusicLayerViewModelTestsBuilder
{
    private static readonly Lazy<JsonSerializerOptions> GameOptions = new(() =>
    {
        Game game = new(NullLoggerFactory.Instance);
        game.Data.AddResolver(AudioJsonContext.Default);
        return game.Data.Options;
    });

    public MusicArrangement Arrangement { get; } = new() { Tempo = 96, Bus = AudioBusType.Music };

    public int Edits { get; private set; }

    public int GainEdits { get; private set; }

    /// <summary>The project's sounds and groups the layer picks from.</summary>
    public SoundGroupsTestsBuilder Groups { get; } = new();

    public SoundGroups SoundGroups { get; private set; } = null!;

    public MusicLayerViewModelTestsBuilder WithCue(string name, double bar, double bars)
    {
        Arrangement.Cues.Add(new MusicCue { Name = name, Bar = bar, Bars = bars });
        return this;
    }

    public MusicLayerViewModel Build(MusicLayer layer)
    {
        if (!Arrangement.Layers.Contains(layer))
        {
            Arrangement.Layers.Add(layer);
        }

        JsonTypeInfo layerType = GameOptions.Value.GetTypeInfo(typeof(MusicLayer));
        SoundGroups = Groups.Build();
        MusicLayerViewModel model = new(layer, layerType, () => Edits++, null, () => Arrangement.Tempo, () => Arrangement.Bus, () => GainEdits++, SoundGroups);
        model.Refresh(Arrangement);
        return model;
    }
}
