using Straylight.Framework.Gameplay.Animation.Clips;

namespace FlickerVoid.Tools.Builder.Formats;

/// <summary>A curve's value at a time of a clip file, in seconds, and how it runs from there to the next key.</summary>
public sealed class ClipFileKey
{
    public float Time { get; set; }

    public float Value { get; set; }

    public KeyShape Shape { get; set; }
}
