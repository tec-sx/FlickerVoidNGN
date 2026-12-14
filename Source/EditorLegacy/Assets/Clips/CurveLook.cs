namespace FlickerVoid.EditorLegacy.Assets.Clips;

/// <summary>What a curve's lane draws under its keys: the line through them.</summary>
public sealed record CurveLook(IReadOnlyList<CurvePoint> Points);
