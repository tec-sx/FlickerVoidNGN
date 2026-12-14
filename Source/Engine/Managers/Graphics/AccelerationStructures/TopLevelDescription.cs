namespace Straylight.Engine.Managers.Graphics.AccelerationStructures;

/// <summary>How many instances a top-level acceleration structure can hold.</summary>
public struct TopLevelDescription
{
    public int InstanceCapacity;

    /// <summary>Shown in debuggers and validation messages.</summary>
    public string? Name;

    public TopLevelDescription(int instanceCapacity)
    {
        InstanceCapacity = instanceCapacity;
    }
}
