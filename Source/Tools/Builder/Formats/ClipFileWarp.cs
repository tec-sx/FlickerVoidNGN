using Straylight.Framework.Gameplay.Animation.Clips;

namespace FlickerVoid.Tools.Builder.Formats;

/// <summary>
/// A window of a clip file in which a joint is bent to reach a target the game names, such as the right hand to a door's handle,
/// from and to a time in seconds; a joint left empty warps the character's root.
/// </summary>
public sealed class ClipFileWarp
{
    public string Joint { get; set; } = string.Empty;

    /// <summary>The name of the place the game gives, such as <c>Handle</c> or <c>Use point</c>.</summary>
    public string Target { get; set; } = string.Empty;

    public float From { get; set; }

    public float To { get; set; }

    public WarpChannels Warps { get; set; } = WarpChannels.Both;
}
