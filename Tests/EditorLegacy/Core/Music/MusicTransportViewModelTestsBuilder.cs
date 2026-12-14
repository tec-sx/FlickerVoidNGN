using System.Collections.ObjectModel;

using FlickerVoid.EditorLegacy.Core.Music;
using FlickerVoid.EditorLegacy.Core.Music.Arrangements;
using FlickerVoid.EngineLegacy.Audio.Music;
using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EditorLegacy.Core.Tests.Music;

/// <summary>
/// Builds the transport of an arrangement at 240 BPM (a bar a second) laid out on the timeline, with a mixer of its layers and a
/// preview that plays one-bar loops from a Content folder of its own; it records each play state the transport shows.
/// </summary>
internal sealed class MusicTransportViewModelTestsBuilder : IDisposable
{
    private readonly MusicTestContent _content = new MusicTestContent().WithWav("Loop.wav", 1);

    public MusicArrangement Arrangement { get; } = new() { Tempo = 240 };

    public List<CuePlayState> Shown { get; } = [];

    public ArrangementTimeline Timeline { get; private set; } = null!;

    public MusicPreview Preview => _content.Preview();

    public bool HasPreview { get; set; } = true;

    /// <summary>A cue over bars, triggered by a tag when one is given.</summary>
    public MusicTransportViewModelTestsBuilder WithCue(string name, double bar, double bars, string? tag = null)
    {
        MusicCue cue = new() { Name = name, Bar = bar, Bars = bars };
        if (tag is not null)
        {
            cue.Triggers.Add(new Tag(tag));
        }

        Arrangement.Cues.Add(cue);
        return this;
    }

    /// <summary>A layer looping <c>Loop.wav</c> over bars, from 1; asked for by a tag when one is given.</summary>
    public MusicTransportViewModelTestsBuilder WithLayer(string name, double bars, string? tag = null)
    {
        MusicLayer layer = new() { Name = name, Clips = [new MusicClip { Sound = "Loop.wav", Bar = 1, Bars = bars }] };
        if (tag is not null)
        {
            layer.Triggers.Add(new Tag(tag));
        }

        Arrangement.Layers.Add(layer);
        return this;
    }

    /// <summary>A shot layer of <c>Loop.wav</c> with blocks on bars of the arrangement, triggered by a tag when one is given.</summary>
    public MusicTransportViewModelTestsBuilder WithShot(string name, double[] bars, string? tag = null)
    {
        List<MusicShotBlock> blocks = bars.Select(bar => new MusicShotBlock { Bar = bar }).ToList();
        MusicShot shot = new() { Name = name, Sound = "Loop.wav", Blocks = blocks };
        if (tag is not null)
        {
            shot.Triggers.Add(new Tag(tag));
        }

        Arrangement.Shots.Add(shot);
        return this;
    }

    public MusicTransportViewModelTestsBuilder WithContent(string name, string text)
    {
        _content.WithText(name, text);
        return this;
    }

    public MusicTransportViewModel Build()
    {
        ClipCatalog catalog = new(_ => null);
        Timeline = new ArrangementTimeline(Arrangement, catalog, null, "Music/Street.fvmusic");
        MusicEditorServices services = new() { Preview = HasPreview ? _content.Preview : null };
        ObservableCollection<MusicLayerViewModel> layers = [];
        MusicMixerViewModel mixer = new(layers, services, () => Arrangement.Bus);
        return new MusicTransportViewModel("Music/Street.fvmusic", Arrangement, Timeline.Timeline, services, mixer, Shown.Add, Timeline.Shots);
    }

    /// <summary>Runs the transport until a condition holds or about four seconds passed, sleeping between ticks so the device plays on.</summary>
    public static void PumpUntil(MusicTransportViewModel transport, Func<bool> done)
    {
        DateTime end = DateTime.UtcNow.AddSeconds(4);
        while (!done() && DateTime.UtcNow < end)
        {
            transport.Tick(TimeSpan.FromMilliseconds(10));
            Thread.Sleep(5);
        }
    }

    public static void Pump(MusicTransportViewModel transport, int ticks)
    {
        for (int tick = 0; tick < ticks; tick++)
        {
            transport.Tick(TimeSpan.FromMilliseconds(10));
            Thread.Sleep(5);
        }
    }

    public void Dispose() => _content.Dispose();
}
