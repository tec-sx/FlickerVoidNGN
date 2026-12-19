namespace Straylight.Editor.Core.Architect;

/// <summary>A fitting a pack offers: its template's path in the content, its name and pack, and the opening its <c>fitting</c> row asks for.</summary>
public sealed class FittingChoice
{
    public FittingChoice(string path, string name, string pack)
    {
        Path = path;
        Name = name;
        Pack = pack;
    }

    public string Path { get; }

    public string Name { get; }

    public string Pack { get; }

    public float Width { get; set; } = 1;

    public float Height { get; set; } = 2.1f;

    /// <summary>The anchor's name as the row writes it: bottom, top or free.</summary>
    public string Anchor { get; set; } = "bottom";

    public float Lift { get; set; }
}
