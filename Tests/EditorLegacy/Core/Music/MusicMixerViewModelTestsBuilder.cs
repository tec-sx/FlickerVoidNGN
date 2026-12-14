using System.Collections.ObjectModel;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using FlickerVoid.EditorLegacy.Core.Music;
using FlickerVoid.EngineLegacy.Audio.Music;
using FlickerVoid.EngineLegacy.Audio.Serialization;
using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Runtime.Loop;

using Microsoft.Extensions.Logging.Abstractions;

namespace FlickerVoid.EditorLegacy.Core.Tests.Music;

/// <summary>
/// Builds the mixer of an arrangement's layers at 240 BPM over a preview that plays one-bar loops from a Content folder of its own;
/// <see cref="Play"/> starts the arrangement in the preview as the transport does.
/// </summary>
internal sealed class MusicMixerViewModelTestsBuilder : IDisposable
{
    private static readonly Lazy<JsonSerializerOptions> GameOptions = new(() =>
    {
        Game game = new(NullLoggerFactory.Instance);
        game.Data.AddResolver(AudioJsonContext.Default);
        return game.Data.Options;
    });

    private readonly MusicTestContent _content = new MusicTestContent().WithWav("Loop.wav", 1);

    public MusicArrangement Arrangement { get; } = new() { Tempo = 240 };

    public ObservableCollection<MusicLayerViewModel> Layers { get; } = [];

    public MusicPreview Preview => _content.Preview();

    public MusicMixerViewModelTestsBuilder WithLayer(string name, float gain = 1, string? tag = null)
    {
        MusicLayer layer = new() { Name = name, Gain = gain, Clips = [new MusicClip { Sound = "Loop.wav", Bar = 1, Bars = 4 }] };
        if (tag is not null)
        {
            layer.Triggers.Add(new Tag(tag));
        }

        Arrangement.Layers.Add(layer);
        return this;
    }

    public MusicMixerViewModel Build()
    {
        JsonTypeInfo layerType = GameOptions.Value.GetTypeInfo(typeof(MusicLayer));
        foreach (MusicLayer layer in Arrangement.Layers)
        {
            Layers.Add(new MusicLayerViewModel(layer, layerType, () => { }, null));
        }

        MusicEditorServices services = new() { Preview = _content.Preview };
        MusicMixerViewModel mixer = new(Layers, services, () => Arrangement.Bus);
        foreach (MusicLayerViewModel layer in Layers)
        {
            layer.MixChanged += mixer.PushLayer;
        }

        return mixer;
    }

    public void Play(MusicMixerViewModel mixer)
    {
        mixer.Attach(Preview);
        Preview.Music.Preview("Music/Street.fvmusic", Arrangement);
    }

    /// <summary>Runs the preview and the mixer for ticks of 10 ms, sleeping between them so the device plays on.</summary>
    public void Pump(MusicMixerViewModel mixer, int ticks, bool playing = true)
    {
        for (int tick = 0; tick < ticks; tick++)
        {
            Preview.Tick(TimeSpan.FromMilliseconds(10));
            mixer.Follow(TimeSpan.FromMilliseconds(10), playing);
            Thread.Sleep(5);
        }
    }

    public void Dispose() => _content.Dispose();
}
