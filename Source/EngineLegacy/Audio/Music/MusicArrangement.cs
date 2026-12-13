using System.ComponentModel.DataAnnotations;

using FlickerVoid.EngineLegacy.Audio.Mixing;

namespace FlickerVoid.EngineLegacy.Audio.Music;

/// <summary>
/// Music or ambience as an arrangement of layers on a timeline (a <c>music</c> data asset, <c>.fvmusic</c>): a tempo and meter that
/// make its grid of beats, bars and phrases; layers of clips on the bars; cues, the named regions it loops in until another is
/// asked for; markers that tell gameplay the music passed them; and shots, single sounds fired on the grid. A tempo of 0 makes an
/// arrangement without a grid, such as an ambience, whose layers loop their files and whose cue changes cross-fade at once.
/// </summary>
public sealed class MusicArrangement
{
    /// <summary>The extension of music files; a <c>.fvdata</c> file of type <c>music</c> reads the same.</summary>
    public const string Extension = ".fvmusic";

    /// <summary>Beats a minute; 0 for no grid.</summary>
    [Range(0, 400)]
    public float Tempo { get; set; } = 120;

    /// <summary>Whether, pushed over another arrangement, it plays on that one's tempo and meter instead of its own.</summary>
    public bool TempoFromBelow { get; set; }

    [Range(1, 16)]
    public int BeatsPerBar { get; set; } = 4;

    [Range(1, 64)]
    public int PhraseBars { get; set; } = 4;

    /// <summary>The bus its layers play on, and the stack it belongs to: one arrangement of a bus is heard at a time.</summary>
    public AudioBusType Bus { get; set; } = AudioBusType.Music;

    public float Gain { get; set; } = 1;

    public List<MusicLayer> Layers { get; set; } = [];

    /// <summary>The regions it loops in; they don't overlap, and the first is played while nothing asks for another.</summary>
    public List<MusicCue> Cues { get; set; } = [];

    public List<MusicMarker> Markers { get; set; } = [];

    public List<MusicShot> Shots { get; set; } = [];

    /// <summary>A copy on another arrangement's tempo and meter.</summary>
    public MusicArrangement WithGridOf(MusicArrangement other)
    {
        MusicArrangement copy = (MusicArrangement)MemberwiseClone();
        copy.Tempo = other.Tempo;
        copy.BeatsPerBar = other.BeatsPerBar;
        return copy;
    }
}
