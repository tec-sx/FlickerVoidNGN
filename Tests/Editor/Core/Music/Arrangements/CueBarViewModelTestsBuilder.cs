using FlickerVoid.Editor.Core.Music;
using FlickerVoid.Editor.Core.Music.Arrangements;
using FlickerVoid.Engine.Audio.Music;
using FlickerVoid.Engine.Gameplay.Tags;

namespace FlickerVoid.Editor.Core.Tests.Music.Arrangements;

/// <summary>Builds the cue bar of an arrangement and records the cues it triggers and the layers it asks for or lets go.</summary>
internal sealed class CueBarViewModelTestsBuilder
{
    public MusicArrangement Arrangement { get; } = new() { Tempo = 120 };

    public List<string> Triggered { get; } = [];

    public List<(string Layer, bool On)> Asked { get; } = [];

    public List<string> Fired { get; } = [];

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

    public CueBarViewModelTestsBuilder WithShot(string name, MusicQuantize snap = MusicQuantize.Bar)
    {
        Arrangement.Shots.Add(new MusicShot { Name = name, Sound = $"Music/{name}.ogg", Snap = snap });
        return this;
    }

    public CueBarViewModel Build() => new(Arrangement, cue => Triggered.Add(cue.Name), (layer, on) => Asked.Add((layer.Name, on)), shot => Fired.Add(shot.Name));

    /// <summary>A Shots lane over the arrangement, to show the shot buttons what plays.</summary>
    public ShotLaneViewModel BuildLane() => new(Arrangement, "Music/Street.fvmusic");

    public static MusicShotEvent Shot(string shot, MusicShotEventKind kind, double wait) => new("Music/Street.fvmusic", shot, kind, wait, 1);
}
