using System;
using System.Collections.Generic;

using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Animation.Graphs;

/// <summary>
/// A character's play of a pose graph at one moment: the nodes' memory and values, what they read, the parameters, tags, level of
/// detail, scopes, stored poses and the poses fades start from. <see cref="PoseGraphInstance.Restore"/> puts it back in the same session,
/// so the graph plays on exactly as it did; it holds the compiled graph and its playables, so saves do not write it.
/// </summary>
public sealed class PoseGraphSnapshot
{
    internal PoseGraphSnapshot()
    {
    }

    internal PoseGraph Graph = null!;

    internal float[] Memory = Array.Empty<float>();

    internal float[] Values = Array.Empty<float>();

    internal bool[] Active = Array.Empty<bool>();

    internal ulong[] Reads = Array.Empty<ulong>();

    internal float[] Parameters = Array.Empty<float>();

    internal Dictionary<string, float> Extra = new Dictionary<string, float>();

    internal ScopeState[] Scopes = Array.Empty<ScopeState>();

    internal Tag[] Tags = Array.Empty<Tag>();

    internal float[][] StoredPoses = Array.Empty<float[]>();

    /// <summary>The poses the scopes' cross-fades start from, null where a scope holds none.</summary>
    internal float[]?[] HeldPoses = Array.Empty<float[]?>();

    internal int Lod;

    internal int FrameLod;

    internal float DeltaTime;
}
