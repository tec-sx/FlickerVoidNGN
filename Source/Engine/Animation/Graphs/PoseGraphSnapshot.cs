using FlickerVoid.Engine.Gameplay.Tags;

namespace FlickerVoid.Engine.Animation.Graphs;

/// <summary>
/// A character's play of a pose graph at one moment: the nodes' memory and values, what they read, the parameters, tags, level of
/// detail, scopes and stored poses. <see cref="PoseGraphInstance.Restore"/> puts it back, so the graph plays on exactly as it did.
/// </summary>
public sealed class PoseGraphSnapshot
{
    internal PoseGraphSnapshot()
    {
    }

    internal PoseGraph Graph { get; init; } = null!;

    internal float[] Memory { get; init; } = [];

    internal float[] Values { get; init; } = [];

    internal bool[] Active { get; init; } = [];

    internal ulong[] Reads { get; init; } = [];

    internal float[] Parameters { get; init; } = [];

    internal Dictionary<string, float> Extra { get; init; } = [];

    internal ScopeState[] Scopes { get; init; } = [];

    internal Tag[] Tags { get; init; } = [];

    internal float[][] StoredPoses { get; init; } = [];

    /// <summary>The poses the scopes' cross-fades start from, null where a scope holds none.</summary>
    internal float[]?[] HeldPoses { get; init; } = [];

    internal int Lod { get; init; }

    internal int FrameLod { get; init; }

    internal float DeltaTime { get; init; }
}
