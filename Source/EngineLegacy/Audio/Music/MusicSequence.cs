namespace FlickerVoid.EngineLegacy.Audio.Music;

/// <summary>What a <see cref="MusicSequencer"/> decided over a stretch of frames: the sounds to start and stop, and what the music passed.</summary>
public sealed class MusicSequence
{
    public List<MusicVoiceStart> Starts { get; } = [];

    public List<MusicVoiceStop> Stops { get; } = [];

    public List<MusicCueEvent> Cues { get; } = [];

    public List<MusicMarkerEvent> Markers { get; } = [];

    public List<MusicShotEvent> Shots { get; } = [];

    /// <summary>The latest beat the music reached, when it reached a new one.</summary>
    public MusicBeatEvent? Beat { get; set; }

    public void Clear()
    {
        Starts.Clear();
        Stops.Clear();
        Cues.Clear();
        Markers.Clear();
        Shots.Clear();
        Beat = null;
    }
}
