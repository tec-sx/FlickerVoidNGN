namespace FlickerVoid.EditorLegacy.Core.Setups.Live;

/// <summary>
/// A live character's pose graph in one frame, read while the Pose graph view shows it: how many pose nodes run at most, the level of
/// detail it played at, each node's report by id, and the pose of the node watched on the canvas.
/// </summary>
public sealed record LiveGraph(int RunCount, int Lod, IReadOnlyDictionary<string, LiveNode> Nodes, LivePose? Watched);
