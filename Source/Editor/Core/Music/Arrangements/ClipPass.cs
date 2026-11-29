using FlickerVoid.Engine.Audio.Music;

namespace FlickerVoid.Editor.Core.Music.Arrangements;

/// <summary>One pass of a clip's file on the timeline: the first is the clip, the rest repeat it to fill its bars.</summary>
public sealed record ClipPass(MusicLayer Layer, MusicClip Clip, int Pass, double FileBars);
