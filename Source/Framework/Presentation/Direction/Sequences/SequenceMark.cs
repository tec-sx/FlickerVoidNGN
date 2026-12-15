using Straylight.Framework.Rules;

namespace Straylight.Framework.Presentation.Direction.Sequences;

/// <summary>A moment of a track, at a time of the track's own: its target is told, and the sequence's events list it.</summary>
public readonly struct SequenceMark
{
    public readonly float Time;
    public readonly Tag Mark;

    public SequenceMark(float time, Tag mark)
    {
        Time = time;
        Mark = mark;
    }
}
