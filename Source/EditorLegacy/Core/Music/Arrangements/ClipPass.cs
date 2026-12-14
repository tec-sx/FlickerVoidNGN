using FlickerVoid.EngineLegacy.Audio.Music;

namespace FlickerVoid.EditorLegacy.Core.Music.Arrangements;

/// <summary>One pass of a clip's file on the timeline, a section of its loop: the first is the clip, the rest repeat it to fill its bars.</summary>
public sealed record ClipPass(MusicLayer Layer, MusicClip Clip, int Pass, double FileBars)
{
    /// <summary>Where the section starts on the timeline, in bars from 0.</summary>
    public double Start => Clip.Bar - 1 + (Pass * FileBars);

    /// <summary>Where the section ends: a file's length on, or the clip's end where that comes first.</summary>
    public double End => Math.Min(Start + FileBars, Clip.Bar - 1 + Clip.Bars);
}
