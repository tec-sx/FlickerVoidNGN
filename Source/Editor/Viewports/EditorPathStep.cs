namespace Straylight.Editor.Viewports;

/// <summary>One editor on the way down the stack in the bottom bar: its name, and how many lie under it, which a click goes back to.</summary>
public sealed class EditorPathStep
{
    public EditorPathStep(string name, int depth)
    {
        Name = name;
        Depth = depth;
    }

    public string Name { get; }

    /// <summary>How many editors lie under it: 0 for the scene.</summary>
    public int Depth { get; }
}
