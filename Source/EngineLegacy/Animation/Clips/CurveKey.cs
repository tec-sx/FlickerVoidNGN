namespace FlickerVoid.EngineLegacy.Animation.Clips;

/// <summary>A curve's value at a time, in seconds, and how it runs to the next key.</summary>
public readonly record struct CurveKey(float Time, float Value, KeyShape Shape);
