namespace Straylight.Framework.Behaviour;

/// <summary>How an agent's task stands: still going, or ended well or badly.</summary>
public enum TaskStatusType : byte
{
    Running,
    Succeeded,
    Failed,
}
