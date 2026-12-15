namespace Straylight.Framework.Presentation.Direction.Moods;

/// <summary>
/// How a camera finishes the picture, read from a <c>.sllens</c> file: its bloom, dirt, vignette, flare, tonemapper, canvas, the
/// sky's field of view and its depth fade, only the values the lens owns. A scene has one; a shot may have its own, laid over the
/// scene's while it is live.
/// </summary>
public sealed class Lens
{
    public const string Extension = ".sllens";

    public readonly MoodFile Values;

    public Lens(MoodFile values)
    {
        Values = values;
    }

    public string Path
    {
        get
        {
            return Values.Path;
        }
    }

    /// <summary>Sets the values the lens names on the mood.</summary>
    public void Apply(MoodSample mood)
    {
        Values.Blend(mood, 1);
    }
}
