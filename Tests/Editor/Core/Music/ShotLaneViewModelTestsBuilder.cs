using FlickerVoid.Editor.Core.Music;
using FlickerVoid.Engine.Audio.Music;

namespace FlickerVoid.Editor.Core.Tests.Music;

/// <summary>Builds the Shots lane of an arrangement at 120 BPM in 4/4 with a Street cue looping bars 1 to 8 and the shots given.</summary>
internal sealed class ShotLaneViewModelTestsBuilder
{
    public MusicArrangement Arrangement { get; } = new() { Tempo = 120, BeatsPerBar = 4, PhraseBars = 4 };

    public ShotLaneViewModelTestsBuilder()
    {
        Arrangement.Cues.Add(new MusicCue { Name = "Street", Bar = 1, Bars = 8 });
    }

    public ShotLaneViewModelTestsBuilder WithShots(params string[] names)
    {
        foreach (string name in names)
        {
            Arrangement.Shots.Add(new MusicShot { Name = name, Sound = $"Music/{name}.ogg" });
        }

        return this;
    }

    public const string Path = "Music/Street.fvmusic";

    /// <summary>Each sound's length in units of the timeline, as the arrangement measures it; none known by default.</summary>
    public Dictionary<string, double> Lengths { get; } = [];

    public ShotLaneViewModel Build() => new(Arrangement, Path, measure: sound => Lengths.TryGetValue(sound, out double length) ? length : null);

    public static MusicShotEvent Queued(string shot, double wait, double length) => new(Path, shot, MusicShotEventKind.Queued, wait, length);

    public static MusicShotEvent Started(string shot, double length) => new(Path, shot, MusicShotEventKind.Started, 0, length);

    public static MusicShotEvent Ended(string shot) => new(Path, shot, MusicShotEventKind.Ended);
}
