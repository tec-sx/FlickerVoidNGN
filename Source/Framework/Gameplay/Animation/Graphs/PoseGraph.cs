using System;
using System.Collections.Generic;
using Straylight.Framework.Gameplay.Animation.Logic;
using Straylight.Framework.Gameplay.Animation.Skeletons;
using Straylight.Framework.Gameplay.Animation.Timelines;

namespace Straylight.Framework.Gameplay.Animation.Graphs;

/// <summary>
/// A pose graph compiled for a body: its pose nodes in the order they run, chains of blends fused into one, the joints each node's
/// pose is needed at for each level of detail, and the pose buffers assigned so each node writes into an input's buffer where it
/// can. Shared by every character of the body playing the graph, each with its own <see cref="PoseGraphInstance"/>.
/// </summary>
public sealed class PoseGraph
{
    /// <summary>The levels of detail the needs are worked out for, 0 the nearest.</summary>
    public const int LodCount = 4;

    internal PoseGraph()
    {
    }

    public Body Body = null!;

    /// <summary>How many pose buffers a character needs for the whole graph.</summary>
    public int BufferCount;

    /// <summary>The names of the values game code sets, read by the graph's parameter nodes.</summary>
    public IReadOnlyList<string> Parameters = Array.Empty<string>();

    public IReadOnlyList<string> Scopes = Array.Empty<string>();

    /// <summary>The names game code stores poses under for the graph's stored pose nodes.</summary>
    public IReadOnlyList<string> StoredPoses = Array.Empty<string>();

    /// <summary>The setup's state machines, compiled.</summary>
    public IReadOnlyList<StateMachine> Machines = Array.Empty<StateMachine>();

    /// <summary>The setup's own parameters, with their defaults and bindings.</summary>
    public IReadOnlyDictionary<string, SetupParameter> SetupParameters = new Dictionary<string, SetupParameter>();

    /// <summary>The setup's timelines, checked, by name.</summary>
    public IReadOnlyDictionary<string, Timeline> Timelines = new Dictionary<string, Timeline>();

    /// <summary>The pose nodes in the order they run, each once; a fused chain of blends is one node.</summary>
    internal IReadOnlyList<GraphNode> Schedule
    {
        get
        {
            GraphNode[] schedule = new GraphNode[Order.Length];
            for (int step = 0; step < Order.Length; step++)
            {
                schedule[step] = Nodes[Order[step]];
            }

            return schedule;
        }
    }

    internal GraphNode[] Nodes = Array.Empty<GraphNode>();

    internal PoseNode?[] PoseNodes = Array.Empty<PoseNode?>();

    internal ValueNode?[] ValueNodes = Array.Empty<ValueNode?>();

    internal GraphPin[][] Pins = Array.Empty<GraphPin[]>();

    internal int[][] Sources = Array.Empty<int[]>();

    internal float[][] Defaults = Array.Empty<float[]>();

    internal object?[] Data = Array.Empty<object?>();

    internal int[] MemoryOffsets = Array.Empty<int>();

    internal int MemorySize;

    /// <summary>Each pose node's buffer, -1 for the rest.</summary>
    internal int[] Buffers = Array.Empty<int>();

    /// <summary>Per level of detail, the joints each pose node's pose is needed at, null where every joint is.</summary>
    internal float[]?[][] Needs = Array.Empty<float[]?[]>();

    internal GraphStep[] Steps = Array.Empty<GraphStep>();

    /// <summary>The pose nodes, each after its inputs.</summary>
    internal int[] Order = Array.Empty<int>();

    /// <summary>The value nodes, each after its inputs.</summary>
    internal int[] ValueOrder = Array.Empty<int>();

    /// <summary>The node whose pose is the graph's, -1 when the output is unlinked.</summary>
    internal int Root;

    internal float[] ParameterValues = Array.Empty<float>();

    internal Dictionary<string, int> Ids = new Dictionary<string, int>();

    /// <summary>Whether a clip the graph plays itself scales a joint, so its characters' skins need their scales.</summary>
    internal bool ScalesJoints;

    /// <summary>Whether the graph has a feet node, so its characters need the ground under their feet found.</summary>
    internal bool StandsFeet;

    /// <summary>By trait slot, the farthest level of detail a node needing the trait runs at; -1 where no node needs it.</summary>
    internal int[] TraitLods = Array.Empty<int>();

    /// <summary>By trait slot, whether a node needing the trait runs while its character is off screen.</summary>
    internal bool[] TraitsOffScreen = Array.Empty<bool>();

    /// <summary>Whether a node of the graph needs the trait at the slot prepared (<see cref="GraphNode.NeededTrait"/>).</summary>
    public bool NeedsTrait(int slot)
    {
        return (uint)slot < (uint)TraitLods.Length && TraitLods[slot] >= 0;
    }

    /// <summary>Whether a node needing the trait at the slot runs for a character at the level of detail, on or off screen.</summary>
    internal bool RunsTrait(int slot, int lod, bool onScreen)
    {
        if ((uint)slot >= (uint)TraitLods.Length || lod > TraitLods[slot])
        {
            return false;
        }

        return onScreen || TraitsOffScreen[slot];
    }

    internal int NodeCount
    {
        get
        {
            return Nodes.Length;
        }
    }

    /// <summary>
    /// Compiles the graph for the body, finding its clips in <paramref name="assets"/>; throws <see cref="InvalidDataException"/>
    /// naming what is wrong for a graph without one output, a link to a missing node or pin or of the wrong kind, two links into
    /// one pin, a loop, or a mask, scope or clip that can't be found.
    /// </summary>
    public static PoseGraph Compile(PoseGraphFile file, Body body, IAnimationAssets assets)
    {
        PoseGraphCompiler compiler = new PoseGraphCompiler(file, body, assets);
        return compiler.Compile();
    }

    /// <summary>How many pose nodes run each frame at most, the output's source last.</summary>
    public int RunCount
    {
        get
        {
            return Order.Length;
        }
    }

    /// <summary>The ids of the graph's nodes, as its file names them.</summary>
    public IReadOnlyCollection<string> NodeIds
    {
        get
        {
            return Ids.Keys;
        }
    }

    /// <summary>Whether the graph has a node of that id.</summary>
    public bool HasNode(string id)
    {
        return Ids.ContainsKey(id);
    }

    /// <summary>Where the pose node of that id runs in the graph's order, from 1; 0 for a value node, the output, or one nothing reads.</summary>
    public int GetOrder(string id)
    {
        if (!Ids.TryGetValue(id, out int node))
        {
            return 0;
        }

        int place = Array.IndexOf(Order, node);
        return place + 1;
    }

    /// <summary>The slot of the parameter of that name, or -1.</summary>
    public int FindParameter(string name)
    {
        for (int slot = 0; slot < Parameters.Count; slot++)
        {
            if (Parameters[slot] == name)
            {
                return slot;
            }
        }

        return -1;
    }

    internal int GetSource(int node, int pin)
    {
        return Sources[node][pin];
    }

    internal float GetDefault(int node, int pin)
    {
        return Defaults[node][pin];
    }

    internal object? GetData(int node)
    {
        return Data[node];
    }

    internal ReadOnlySpan<float> GetNeed(int lod, int node)
    {
        return Needs[lod][node];
    }

    /// <summary>The joints the node of that id is needed at on the level, 1 or 0 for each of the skeleton's joints.</summary>
    internal ReadOnlySpan<float> GetNeed(string id, int lod)
    {
        int node = Ids[id];
        int joints = Body.Skeleton.JointCount;
        float[]? need = Needs[lod][node];
        if (need is not null)
        {
            return need.AsSpan(0, joints);
        }

        float[] every = new float[joints];
        Array.Fill(every, 1);
        return every;
    }
}
