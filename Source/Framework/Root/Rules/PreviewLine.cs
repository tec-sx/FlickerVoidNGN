namespace Straylight.Framework.Rules;

/// <summary>A number of who a definition is tried on, without the definition and with it, as the editor shows it while the definition is edited.</summary>
public sealed class PreviewLine
{
    public PreviewLine(string name, float before, float after)
    {
        Name = name;
        Before = before;
        After = after;
    }

    public string Name { get; }

    public float Before { get; }

    public float After { get; }

    /// <summary>The number's range, for a bar; both 0 for none.</summary>
    public float Least { get; init; }

    public float Most { get; init; }

    /// <summary>A share from 0 to 1, read as a percentage.</summary>
    public bool IsShare { get; init; }

    /// <summary>A rise is a loss, as of drink in the blood.</summary>
    public bool LessIsBetter { get; init; }
}
