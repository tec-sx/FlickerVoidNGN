namespace FlickerVoid.EditorLegacy.Core.Setups.Live;

/// <summary>A stretch of a replay lane, from and to a time in seconds before now (negative), with what it shows.</summary>
public sealed record ReplaySegment(float From, float To, string Text);
