namespace FlickerVoid.EditorLegacy.Assets.Clips;

/// <summary>A curve or a warp window of the clip in its card: its name and what it spans.</summary>
public sealed record ClipListRow(int Index, string Name, string Detail);
