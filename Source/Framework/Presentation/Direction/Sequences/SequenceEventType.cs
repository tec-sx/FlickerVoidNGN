namespace Straylight.Framework.Presentation.Direction.Sequences;

/// <summary>What befell a play: a mark passed, the end reached, a stop asked for, or a skip to the end.</summary>
public enum SequenceEventType : byte
{
    Marked,
    Ended,
    Stopped,
    Skipped,
}
