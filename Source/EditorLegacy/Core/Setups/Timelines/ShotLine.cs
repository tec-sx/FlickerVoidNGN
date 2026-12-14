using System.Numerics;

namespace FlickerVoid.EditorLegacy.Core.Setups.Timelines;

/// <summary>A dashed line in the Timelines view's preview from the joint a warp bends to the place it reaches; chosen for the selected clip.</summary>
public sealed record ShotLine(Vector3 From, Vector3 To, bool IsChosen);
