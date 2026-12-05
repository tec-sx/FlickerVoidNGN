using System.Numerics;

namespace FlickerVoid.Editor.Core.Setups.Timelines;

/// <summary>A place marked in the Timelines view's preview, in the world; chosen when the selected clip names it.</summary>
public sealed record ShotMark(string Label, Vector3 Position, ShotMarkKind Kind, bool IsChosen);
