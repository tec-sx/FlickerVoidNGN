namespace FlickerVoid.Engine.Animation.Clips;

/// <summary>A named value of a clip with one entry per frame, written into the pose's channel of the same name.</summary>
public sealed record ClipCurve(string Name, float[] Values);
