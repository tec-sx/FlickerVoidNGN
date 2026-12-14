using System.Numerics;

namespace FlickerVoid.EditorLegacy.Core.Setups.Live;

/// <summary>A live character's pose in one frame: each joint's place in the model's space and its parent's index (-1 for a root).</summary>
public sealed record LivePose(Vector3[] Joints, int[] Parents);
