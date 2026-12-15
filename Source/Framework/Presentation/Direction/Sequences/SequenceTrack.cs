using System;
using Straylight.Framework.Curves;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Presentation.Direction.Sequences;

/// <summary>
/// One value changing over a sequence: whose (<see cref="Subject"/>, none for the sequence's own subject or for a target that needs
/// nobody), which (<see cref="Target"/>, a tag of the track targets), the track's own time against the sequence's (an empty curve
/// keeps them the same, so a track may be slowed or held without touching its values) and its value over its own time, with marks.
/// </summary>
public sealed class SequenceTrack
{
    public readonly EntityId Subject;
    public readonly Tag Target;
    public readonly Curve Time;
    public readonly Curve Value;

    private readonly SequenceMark[] _marks;

    public SequenceTrack(EntityId subject, Tag target, Curve time, Curve value, SequenceMark[] marks)
    {
        Subject = subject;
        Target = target;
        Time = time;
        Value = value;
        _marks = marks;
    }

    /// <summary>The marks, in order of their time.</summary>
    public ReadOnlySpan<SequenceMark> Marks
    {
        get
        {
            return _marks;
        }
    }

    /// <summary>The track's own time at a time of the sequence.</summary>
    public float GetLocalTime(float time)
    {
        if (Time.Count == 0)
        {
            return time;
        }

        return Time.Evaluate(time);
    }

    /// <summary>The last time the track says anything at: its time curve's end, else its values' or its last mark's.</summary>
    public float GetEnd()
    {
        if (Time.Count > 0)
        {
            return Time.End;
        }

        float end = Value.End;
        if (_marks.Length > 0 && _marks[_marks.Length - 1].Time > end)
        {
            end = _marks[_marks.Length - 1].Time;
        }

        return end;
    }
}
