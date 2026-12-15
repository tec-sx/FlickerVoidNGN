namespace Straylight.Framework.Flow;

/// <summary>What wakes a waiting node: every frame, a change of facts or tags, its time, or only a call from outside.</summary>
public enum FlowWaitType : byte
{
    EveryFrame,
    Facts,
    Time,
    Signal,
}
