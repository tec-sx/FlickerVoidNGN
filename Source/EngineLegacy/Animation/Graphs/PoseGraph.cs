using FlickerVoid.EngineLegacy.Animation.Logic;
using FlickerVoid.EngineLegacy.Animation.Skeletons;

using FlickerVoid.EngineLegacy.Animation.Timelines;

namespace FlickerVoid.EngineLegacy.Animation.Graphs;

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

    public required Body Body { get; init; }

    /// <summary>How many pose buffers a character needs for the whole graph.</summary>
    public required int BufferCount { get; init; }

    /// <summary>The names of the values game code sets, read by the graph's parameter nodes.</summary>
    public required IReadOnlyList<string> Parameters { get; init; }

    public required IReadOnlyList<string> Scopes { get; init; }

    /// <summary>The names game code stores poses under for the graph's stored pose nodes.</summary>
    public required IReadOnlyList<string> StoredPoses { get; init; }

    /// <summary>The setup's state machines, compiled.</summary>
    public IReadOnlyList<StateMachine> Machines { get; init; } = [];

    /// <summary>The setup's own parameters, with their defaults and bindings.</summary>
    public IReadOnlyDictionary<string, SetupParameter> SetupParameters { get; init; } = new Dictionary<string, SetupParameter>();

    /// <summary>The setup's timelines, checked, by name.</summary>
    public IReadOnlyDictionary<string, Timeline> Timelines { get; init; } = new Dictionary<string, Timeline>();

    /// <summary>The pose nodes in the order they run, each once; a fused chain of blends is one node.</summary>
    internal IReadOnlyList<GraphNode> Schedule => Order.Select(node => Nodes[node]).ToArray();

    internal GraphNode[] Nodes { get; init; } = [];

    internal PoseNode?[] PoseNodes { get; init; } = [];

    internal ValueNode?[] ValueNodes { get; init; } = [];

    internal GraphPin[][] Pins { get; init; } = [];

    internal int[][] Sources { get; init; } = [];

    internal float[][] Defaults { get; init; } = [];

    internal object?[] Data { get; init; } = [];

    internal int[] MemoryOffsets { get; init; } = [];

    internal int MemorySize { get; init; }

    /// <summary>Each pose node's buffer, -1 for the rest.</summary>
    internal int[] Buffers { get; init; } = [];

    /// <summary>Per level of detail, the joints each pose node's pose is needed at, null where every joint is.</summary>
    internal float[]?[][] Needs { get; init; } = [];

    internal GraphStep[] Steps { get; init; } = [];

    /// <summary>The pose nodes, each after its inputs.</summary>
    internal int[] Order { get; init; } = [];

    /// <summary>The value nodes, each after its inputs.</summary>
    internal int[] ValueOrder { get; init; } = [];

    /// <summary>The node whose pose is the graph's, -1 when the output is unlinked.</summary>
    internal int Root { get; init; }

    internal float[] ParameterValues { get; init; } = [];

    internal Dictionary<string, int> Ids { get; init; } = [];

    /// <summary>Whether a clip the graph plays itself scales a joint, so its characters' skins need their scales.</summary>
    internal bool ScalesJoints { get; init; }

    internal int NodeCount => Nodes.Length;

    /// <summary>
    /// Compiles the graph for the body, finding its clips in <paramref name="assets"/>; throws <see cref="InvalidDataException"/>
    /// naming what is wrong for a graph without one output, a link to a missing node or pin or of the wrong kind, two links into
    /// one pin, a loop, or a mask, scope or clip that can't be found.
    /// </summary>
    public static PoseGraph Compile(PoseGraphFile file, Body body, IAnimationAssets assets)
    {
        PoseGraphCompiler compiler = new(file, body, assets);
        return compiler.Compile();
    }

    /// <summary>How many pose nodes run each frame at most, the output's source last.</summary>
    public int RunCount => Order.Length;

    /// <summary>The ids of the graph's nodes, as its file names them.</summary>
    public IReadOnlyCollection<string> NodeIds => Ids.Keys;

    /// <summary>Whether the graph has a node of that id.</summary>
    public bool HasNode(string id) => Ids.ContainsKey(id);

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

    internal int GetSource(int node, int pin) => Sources[node][pin];

    internal float GetDefault(int node, int pin) => Defaults[node][pin];

    internal object? GetData(int node) => Data[node];

    internal ReadOnlySpan<float> GetNeed(int lod, int node) => Needs[lod][node];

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
