using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Presentation.Direction.Sequences;

/// <summary>One thing that befell a play: whose sequence, on whom, and for a mark which one and on whom its track was aimed.</summary>
public readonly struct SequenceEvent
{
    public readonly SequenceEventType Type;
    public readonly SequenceHandle Play;
    public readonly Sequence Sequence;

    /// <summary>The play's subject, or the subject of the track a mark is on.</summary>
    public readonly Entity Subject;

    /// <summary>The mark passed; none for the other events.</summary>
    public readonly Tag Mark;

    public SequenceEvent(SequenceEventType type, SequenceHandle play, Sequence sequence, Entity subject, Tag mark)
    {
        Type = type;
        Play = play;
        Sequence = sequence;
        Subject = subject;
        Mark = mark;
    }
}
