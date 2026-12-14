using System.Numerics;

using FlickerVoid.EditorLegacy.Core.Music;
using FlickerVoid.EditorLegacy.Core.Music.Arrangements;
using FlickerVoid.EngineLegacy.Audio.Mixing;
using FlickerVoid.EngineLegacy.Audio.Music;

namespace FlickerVoid.EditorLegacy.Core.Tests.Music.Arrangements;

/// <summary>
/// Builds the timeline of an arrangement at 120 BPM in 4/4, where a bar is two seconds, over sound files of whole bars that a
/// catalog measures; layers, cues, fills and markers are added before <see cref="Build"/>.
/// </summary>
internal sealed class ArrangementTimelineTestsBuilder
{
    private readonly Dictionary<string, SoundClip> _sounds = new(StringComparer.OrdinalIgnoreCase);

    public MusicArrangement Arrangement { get; } = new() { Tempo = 120, BeatsPerBar = 4, PhraseBars = 4 };

    public ClipCatalog Catalog { get; }

    public ArrangementTimelineTestsBuilder()
    {
        Catalog = new ClipCatalog(file => _sounds.GetValueOrDefault(file));
    }

    public ArrangementTimelineTestsBuilder WithSound(string file, double bars)
    {
        int frames = (int)(bars * 2 * 48000);
        _sounds[file] = new SoundClip(new float[frames], 1, 48000);
        return this;
    }

    public MusicLayer WithLayer(string name, params MusicClip[] clips)
    {
        MusicLayer layer = new() { Name = name, Clips = [.. clips] };
        Arrangement.Layers.Add(layer);
        return layer;
    }

    public MusicCue WithCue(string name, double bar, double bars, Vector3? color = null)
    {
        MusicCue cue = new() { Name = name, Bar = bar, Bars = bars, Color = color ?? CuePalette.Colors[Arrangement.Cues.Count % CuePalette.Colors.Count].Value };
        Arrangement.Cues.Add(cue);
        return cue;
    }

    /// <summary>Adds a shot layer of a sound with blocks on bars of the arrangement (hours plus 1 without a tempo).</summary>
    public MusicShot WithShot(string name, string sound, params double[] bars)
    {
        List<MusicShotBlock> blocks = bars.Select(bar => new MusicShotBlock { Bar = bar }).ToList();
        MusicShot shot = new() { Name = name, Sound = sound, Blocks = blocks };
        Arrangement.Shots.Add(shot);
        return shot;
    }

    public static MusicClip Clip(string sound, double bar, double bars) => new() { Sound = sound, Bar = bar, Bars = bars };

    public static MusicFill Fill(string cue, MusicFillKind kind, string sound) => new() { Cue = cue, Kind = kind, Sound = sound };

    public ArrangementTimeline Build() => new(Arrangement, Catalog);
}
