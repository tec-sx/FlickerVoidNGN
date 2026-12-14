namespace FlickerVoid.EditorLegacy.Core.Setups.Live;

/// <summary>
/// A row of the replay: a machine's states and variations, the tags held, or a parameter's curve (its points, each a time before
/// now and a value, between <see cref="Lowest"/> and <see cref="Highest"/>), named with its value at the replay's time.
/// </summary>
public sealed record ReplayLane(ReplayLaneKind Kind, string Title, string Note, IReadOnlyList<ReplaySegment> Segments, IReadOnlyList<(float Time, float Value)> Points)
{
    public float Lowest => Points.Count == 0 ? 0 : Points.Min(static point => point.Value);

    public float Highest => Points.Count == 0 ? 0 : Points.Max(static point => point.Value);
}
