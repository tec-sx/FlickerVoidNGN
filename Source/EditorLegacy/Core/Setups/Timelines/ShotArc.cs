using System.Numerics;

namespace FlickerVoid.EditorLegacy.Core.Setups.Timelines;

/// <summary>The ground a door's leaf sweeps as it opens, in the world: its hinge's foot, its radius, and the leaf's way shut and the way it opens to.</summary>
public sealed record ShotArc(Vector3 Pivot, float Radius, Vector3 Shut, Vector3 Open);
