namespace Straylight.Framework.Flow;

/// <summary>What a node says after its turn: it waits on, or it is done and the run follows its outputs.</summary>
public enum FlowStatusType : byte
{
    Waiting,
    Done,
}
