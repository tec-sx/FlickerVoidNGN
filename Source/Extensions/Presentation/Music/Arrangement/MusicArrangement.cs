using System.Collections.Generic;
using Straylight.Engine.Managers.Sound;
using Straylight.Extensions.Presentation.Music.Cues;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Presentation.Music.Arrangement;

/// <summary>
/// Music or ambience as layers on a timeline, read from a <c>.slmusic</c> file: a tempo and meter that make its grid of beats, bars
/// and phrases; layers of clips on the bars; cues, the named regions it loops in until another is asked for; markers the music
/// tells as it passes them; and shots, single sounds placed on the grid. A tempo of 0 makes an arrangement without a grid, such as an
/// ambience, whose layers loop their files and whose cue changes cross-fade at once.
/// </summary>
public sealed class MusicArrangement
{
    public const string Extension = ".slmusic";

    /// <summary>The file it was read from; empty for one made in code.</summary>
    public string Path = "";

    /// <summary>Beats a minute; 0 for no grid.</summary>
    public float BeatsPerMinute = 120;

    /// <summary>Whether, pushed over another arrangement, it plays on that one's tempo and meter instead of its own.</summary>
    public bool TempoFromBelow;
    public int BeatsPerBar = 4;
    public int PhraseBars = 4;

    /// <summary>The bus its layers play on, and the stack it belongs to: one arrangement of a bus is heard at a time.</summary>
    public AudioBusType Bus = AudioBusType.Music;
    public float Gain = 1;
    public readonly List<MusicLayer> Layers = new List<MusicLayer>();

    /// <summary>The regions it loops in; they don't overlap, and the first is played while nothing asks for another.</summary>
    public readonly List<MusicCue> Cues = new List<MusicCue>();
    public readonly List<MusicMarker> Markers = new List<MusicMarker>();
    public readonly List<MusicShot> Shots = new List<MusicShot>();

    public MusicArrangement()
    {
    }

    private MusicArrangement(MusicArrangement copied)
    {
        Path = copied.Path;
        BeatsPerMinute = copied.BeatsPerMinute;
        TempoFromBelow = copied.TempoFromBelow;
        BeatsPerBar = copied.BeatsPerBar;
        PhraseBars = copied.PhraseBars;
        Bus = copied.Bus;
        Gain = copied.Gain;
        Layers.AddRange(copied.Layers);
        Cues.AddRange(copied.Cues);
        Markers.AddRange(copied.Markers);
        Shots.AddRange(copied.Shots);
    }

    /// <summary>A copy on another arrangement's tempo and meter, sharing its layers, cues, markers and shots.</summary>
    public MusicArrangement WithGridOf(MusicArrangement other)
    {
        MusicArrangement copy = new MusicArrangement(this);
        copy.BeatsPerMinute = other.BeatsPerMinute;
        copy.BeatsPerBar = other.BeatsPerBar;
        return copy;
    }

    /// <summary>The index of the shot of this name; -1 when it has none.</summary>
    public int FindShot(Tag name)
    {
        for (int i = 0; i < Shots.Count; i++)
        {
            if (Shots[i].Name == name)
            {
                return i;
            }
        }

        return -1;
    }
}
