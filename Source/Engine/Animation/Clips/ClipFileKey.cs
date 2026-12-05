namespace FlickerVoid.Engine.Animation.Clips;

/// <summary>A curve's value at a time of a clip file, in seconds; between keys the value runs straight.</summary>
public sealed class ClipFileKey
{
    public float Time { get; set; }

    public float Value { get; set; }
}
