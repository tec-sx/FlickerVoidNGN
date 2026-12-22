using System.Collections.Generic;
using Straylight.Extensions.Presentation.Music.Playing;

namespace Straylight.Extensions.Presentation.Music.Arrangement;

/// <summary>What a sequencer decided in one call: voices to start and stop, and what the music did, kept until the player clears it.</summary>
public sealed class MusicSequence
{
    public readonly List<MusicVoiceStart> Starts = new List<MusicVoiceStart>(32);
    public readonly List<MusicVoiceStop> Stops = new List<MusicVoiceStop>(32);

    /// <summary>Cues, markers and shots, in the order they happened; the beat apart.</summary>
    public readonly List<MusicEvent> Events = new List<MusicEvent>(16);

    /// <summary>Whether a new beat was reached, the last of them in <see cref="Beat"/>.</summary>
    public bool HasBeat;
    public MusicEvent Beat;

    public void Clear()
    {
        Starts.Clear();
        Stops.Clear();
        Events.Clear();
        HasBeat = false;
    }
}
