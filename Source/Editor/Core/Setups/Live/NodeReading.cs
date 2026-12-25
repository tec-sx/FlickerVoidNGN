namespace Straylight.Editor.Core.Setups.Live;

/// <summary>One thing a node of a character's pose graph tells of its last frame, such as Left foot: locked 0.31 s.</summary>
public readonly struct NodeReading
{
    public NodeReading(string name, string value)
    {
        Name = name;
        Value = value;
    }

    public string Name { get; }

    public string Value { get; }
}
