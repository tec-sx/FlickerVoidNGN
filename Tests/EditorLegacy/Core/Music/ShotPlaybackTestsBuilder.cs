using FlickerVoid.EditorLegacy.Core.Music;
using FlickerVoid.EngineLegacy.Audio.Music;

namespace FlickerVoid.EditorLegacy.Core.Tests.Music;

/// <summary>Builds the playback of the shot layers of an arrangement at 120 BPM in 4/4, each with blocks on bars 3 and 7.</summary>
internal sealed class ShotPlaybackTestsBuilder
{
    public const string Path = "Music/Street.fvmusic";

    public MusicArrangement Arrangement { get; } = new() { Tempo = 120, BeatsPerBar = 4, PhraseBars = 4 };

    /// <summary>Each sound's length in units of the timeline, as the arrangement measures it; none known by default.</summary>
    public Dictionary<string, double> Lengths { get; } = [];

    public ShotPlaybackTestsBuilder WithShots(params string[] names)
    {
        foreach (string name in names)
        {
            List<MusicShotBlock> blocks = [new MusicShotBlock { Bar = 3 }, new MusicShotBlock { Bar = 7 }];
            Arrangement.Shots.Add(new MusicShot { Name = name, Sound = $"Music/{name}.ogg", Blocks = blocks });
        }

        return this;
    }

    public ShotPlayback Build() => new(Arrangement, Path, sound => Lengths.TryGetValue(sound, out double length) ? length : null);

    public static MusicShotEvent Queued(string shot, int block) => new(Path, shot, MusicShotEventKind.Queued, 1, 0.5, block);

    public static MusicShotEvent Started(string shot, int block, double length = 0.5) => new(Path, shot, MusicShotEventKind.Started, 0, length, block);

    public static MusicShotEvent Ended(string shot, int block) => new(Path, shot, MusicShotEventKind.Ended, 0, 0, block);

    public static MusicShotEvent Dropped(string shot, int block) => new(Path, shot, MusicShotEventKind.Dropped, 0, 0, block);
}
