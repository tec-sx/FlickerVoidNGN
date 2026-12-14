namespace FlickerVoid.EditorLegacy.Assets.Clips;

/// <summary>An event of the clip in the Events card: its tag, its time and the time shown.</summary>
public sealed record ClipEventRow(int Index, string Name, float Time, string Detail);
