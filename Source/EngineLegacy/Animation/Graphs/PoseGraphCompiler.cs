using FlickerVoid.EngineLegacy.Animation.Graphs.Nodes;
using FlickerVoid.EngineLegacy.Animation.Logic;
using FlickerVoid.EngineLegacy.Animation.Skeletons;
using FlickerVoid.EngineLegacy.Animation.Timelines;

namespace FlickerVoid.EngineLegacy.Animation.Graphs;

/// <summary>
/// Compiles a pose graph file for a body: checks its nodes and links, fuses chains of blends, orders the nodes inputs first,
/// works out the joints each pose is needed at for each level of detail, and assigns pose buffers by playing the order through,
/// each node writing into the buffer of an input read for the last time there when it can, after the DICE animation graph talk.
/// </summary>
internal sealed class PoseGraphCompiler(PoseGraphFile file, Body body, IAnimationAssets assets)
{
    /// <summary>The most pins a node takes, so a frame's reads fit one flag each in 64 bits.</summary>
    private const int MostPins = 64;

    /// <summary>The most blends fused into one node, so its poses and weights fit the pins.</summary>
    private const int LongestChain = 31;

    private readonly List<GraphNode> _nodes = [];
    private readonly List<GraphPin[]> _pins = [];
    private readonly List<int[]> _sources = [];
    private readonly Dictionary<string, int> _ids = new(StringComparer.Ordinal);
    private readonly List<GraphStep> _steps = [];
    private readonly List<int> _order = [];
    private readonly List<int> _values = [];
    private bool[] _reachable = [];
    private bool[] _scheduled = [];
    private int _root = -1;

    public PoseGraph Compile()
    {
        IndexNodes();
        LinkPins();
        int output = FindOutput();
        CheckLoops();
        _root = _sources[output][0];
        FindReachable();
        FuseBlendChains();
        FindReachable();
        float[][] defaults = ReadDefaults();
        GraphCompileContext context = new(body, assets, file.Scopes);
        object?[] data = CompileNodes(context);
        int[] offsets = PlaceMemory(out int memorySize);
        Schedule();
        GraphPin[][] pins = [.. _pins];
        int[][] sources = [.. _sources];
        float[]?[][] needs = WorkOutNeeds(pins, sources, defaults, data);
        int[] buffers = AssignBuffers(sources, out int bufferCount);
        GraphNode[] nodes = [.. _nodes];
        PoseNode?[] poseNodes = new PoseNode?[nodes.Length];
        ValueNode?[] valueNodes = new ValueNode?[nodes.Length];
        for (int node = 0; node < nodes.Length; node++)
        {
            poseNodes[node] = nodes[node] as PoseNode;
            valueNodes[node] = nodes[node] as ValueNode;
        }

        return new PoseGraph
        {
            Body = body,
            BufferCount = bufferCount,
            Parameters = [.. context.Parameters],
            Scopes = [.. file.Scopes],
            StoredPoses = [.. context.StoredPoses],
            Nodes = nodes,
            PoseNodes = poseNodes,
            ValueNodes = valueNodes,
            Pins = pins,
            Sources = sources,
            Defaults = defaults,
            Data = data,
            MemoryOffsets = offsets,
            MemorySize = memorySize,
            Buffers = buffers,
            Needs = needs,
            Steps = [.. _steps],
            Order = [.. _order],
            ValueOrder = [.. _values],
            Root = _root,
            ParameterValues = [.. context.ParameterValues],
            Ids = _ids,
            ScalesJoints = context.ScalesJoints,
            Machines = CompileMachines(),
            SetupParameters = new Dictionary<string, SetupParameter>(file.Parameters, StringComparer.Ordinal),
            Timelines = CompileTimelines(),
        };
    }

    private Dictionary<string, Timeline> CompileTimelines()
    {
        Dictionary<string, Timeline> timelines = new(StringComparer.Ordinal);
        foreach ((string name, TimelineFile timeline) in file.Timelines)
        {
            timelines[name] = Timeline.Compile(name, timeline, file.Scopes, file.Nodes);
        }

        return timelines;
    }

    private StateMachine[] CompileMachines()
    {
        List<StateMachine> machines = [];
        HashSet<string> scopes = new(StringComparer.Ordinal);
        foreach ((string name, SetupMachine machine) in file.Machines)
        {
            StateMachine compiled = StateMachine.Compile(name, machine, file.Scopes);
            if (!scopes.Add(compiled.Scope))
            {
                throw new InvalidDataException($"Machines share the scope {compiled.Scope}; each machine plays into a scope of its own.");
            }

            machines.Add(compiled);
        }

        return [.. machines];
    }

    private void IndexNodes()
    {
        foreach (GraphNode node in file.Nodes)
        {
            if (string.IsNullOrEmpty(node.Id))
            {
                throw new InvalidDataException("The pose graph has a node without an id.");
            }

            if (!_ids.TryAdd(node.Id, _nodes.Count))
            {
                throw new InvalidDataException($"The pose graph names the node {node.Id} twice.");
            }

            IReadOnlyList<GraphPin> inputs = node.GetInputs(assets);
            GraphPin[] pins = [.. inputs];
            if (pins.Length > MostPins)
            {
                throw new InvalidDataException($"The pose graph's node {node.Id} has {pins.Length} pins; a node takes at most {MostPins}.");
            }

            if (node is ValueNode && pins.Any(pin => pin.Kind == PinKind.Pose))
            {
                throw new InvalidDataException($"The pose graph's node {node.Id} gives a value but takes a pose; a value node takes values only.");
            }

            int[] sources = new int[pins.Length];
            Array.Fill(sources, -1);
            _nodes.Add(node);
            _pins.Add(pins);
            _sources.Add(sources);
        }
    }

    private void LinkPins()
    {
        foreach (GraphLink link in file.Links)
        {
            if (!_ids.TryGetValue(link.From, out int from))
            {
                throw new InvalidDataException($"The pose graph links {link.From}, which isn't one of its nodes, to {link.To}.");
            }

            if (!_ids.TryGetValue(link.To, out int to))
            {
                throw new InvalidDataException($"The pose graph links {link.From} to {link.To}, which isn't one of its nodes.");
            }

            if (_nodes[from] is OutputNode)
            {
                throw new InvalidDataException($"The pose graph links its output node {link.From} to {link.To}; nothing takes the output's pose.");
            }

            int pin = Array.FindIndex(_pins[to], candidate => candidate.Name == link.Input);
            if (pin < 0)
            {
                throw new InvalidDataException($"The pose graph links {link.From} to the node {link.To}, which has no pin {link.Input}.");
            }

            PinKind taken = _pins[to][pin].Kind;
            if (_nodes[from].Output != taken)
            {
                string given = taken == PinKind.Pose ? "value" : "pose";
                string kind = taken == PinKind.Pose ? "pose" : "value";
                throw new InvalidDataException($"The pose graph links the {given} of {link.From} to the {kind} pin {link.Input} of {link.To}.");
            }

            if (_sources[to][pin] >= 0)
            {
                throw new InvalidDataException($"The pose graph has two links into the pin {link.Input} of {link.To}.");
            }

            _sources[to][pin] = from;
        }
    }

    private int FindOutput()
    {
        int output = -1;
        int count = 0;
        for (int node = 0; node < _nodes.Count; node++)
        {
            if (_nodes[node] is OutputNode)
            {
                output = node;
                count++;
            }
        }

        if (count == 0)
        {
            throw new InvalidDataException("The pose graph has no output node.");
        }

        if (count > 1)
        {
            throw new InvalidDataException($"The pose graph has {count} output nodes; it takes one.");
        }

        return output;
    }

    private void CheckLoops()
    {
        byte[] states = new byte[_nodes.Count];
        for (int node = 0; node < _nodes.Count; node++)
        {
            Visit(node, states);
        }
    }

    /// <summary>Walks the node's inputs depth first: a node met again while its own inputs are walked closes a loop.</summary>
    private void Visit(int node, byte[] states)
    {
        if (states[node] == 2)
        {
            return;
        }

        if (states[node] == 1)
        {
            throw new InvalidDataException($"The pose graph loops through the node {_nodes[node].Id}.");
        }

        states[node] = 1;
        foreach (int source in _sources[node])
        {
            if (source >= 0)
            {
                Visit(source, states);
            }
        }

        states[node] = 2;
    }

    private void FindReachable()
    {
        _reachable = new bool[_nodes.Count];
        if (_root >= 0)
        {
            Reach(_root);
        }
    }

    private void Reach(int node)
    {
        if (_reachable[node])
        {
            return;
        }

        _reachable[node] = true;
        foreach (int source in _sources[node])
        {
            if (source >= 0)
            {
                Reach(source);
            }
        }
    }

    /// <summary>
    /// Folds each blend whose only reader is another blend's A into that blend: the outermost becomes one node summing every pose
    /// of the chain by its share of the weights, run after each pose so it needs no more buffers than the chain did.
    /// </summary>
    private void FuseBlendChains()
    {
        int[] readers = new int[_nodes.Count];
        for (int node = 0; node < _nodes.Count; node++)
        {
            if (!_reachable[node])
            {
                continue;
            }

            foreach (int source in _sources[node])
            {
                if (source >= 0)
                {
                    readers[source]++;
                }
            }
        }

        bool[] folded = new bool[_nodes.Count];
        for (int node = 0; node < _nodes.Count; node++)
        {
            int inner = _sources[node].Length > 0 ? _sources[node][BlendNode.A] : -1;
            if (_reachable[node] && _nodes[node] is BlendNode && inner >= 0 && _nodes[inner] is BlendNode && readers[inner] == 1)
            {
                folded[inner] = true;
            }
        }

        for (int head = 0; head < _nodes.Count; head++)
        {
            if (_reachable[head] && _nodes[head] is BlendNode && !folded[head] && _sources[head][BlendNode.A] >= 0 && folded[_sources[head][BlendNode.A]])
            {
                Fuse(head, folded);
            }
        }
    }

    private void Fuse(int head, bool[] folded)
    {
        List<int> chain = [head];
        int inner = _sources[head][BlendNode.A];
        while (inner >= 0 && folded[inner] && chain.Count < LongestChain)
        {
            chain.Add(inner);
            inner = _sources[inner][BlendNode.A];
        }

        chain.Reverse();
        List<int> sources = [_sources[chain[0]][BlendNode.A]];
        List<int> weightSources = [];
        List<float> weights = [];
        foreach (int blend in chain)
        {
            sources.Add(_sources[blend][BlendNode.B]);
            weightSources.Add(_sources[blend][BlendNode.WeightPin]);
            weights.Add(((BlendNode)_nodes[blend]).Weight);
        }

        FusedBlendNode fused = new(_nodes[head].Id, weights);
        _nodes[head] = fused;
        IReadOnlyList<GraphPin> pins = fused.GetInputs(assets);
        _pins[head] = [.. pins];
        _sources[head] = [.. sources, .. weightSources];
    }

    private float[][] ReadDefaults()
    {
        float[][] defaults = new float[_nodes.Count][];
        for (int node = 0; node < _nodes.Count; node++)
        {
            GraphPin[] pins = _pins[node];
            defaults[node] = new float[pins.Length];
            for (int pin = 0; pin < pins.Length; pin++)
            {
                defaults[node][pin] = pins[pin].Default;
            }
        }

        return defaults;
    }

    private object?[] CompileNodes(GraphCompileContext context)
    {
        object?[] data = new object?[_nodes.Count];
        for (int node = 0; node < _nodes.Count; node++)
        {
            if (_reachable[node])
            {
                context.NodeId = _nodes[node].Id;
                data[node] = _nodes[node].Compile(context);
            }
        }

        return data;
    }

    private int[] PlaceMemory(out int size)
    {
        int[] offsets = new int[_nodes.Count];
        size = 0;
        for (int node = 0; node < _nodes.Count; node++)
        {
            offsets[node] = size;
            if (_reachable[node])
            {
                size += _nodes[node].MemorySize;
            }
        }

        return offsets;
    }

    private void Schedule()
    {
        _scheduled = new bool[_nodes.Count];
        if (_root >= 0)
        {
            SchedulePose(_root);
        }
    }

    /// <summary>Orders the pose node after its inputs, in the order of its pins, and its value inputs before it.</summary>
    private void SchedulePose(int node)
    {
        if (_scheduled[node])
        {
            return;
        }

        _scheduled[node] = true;
        PoseNode pose = (PoseNode)_nodes[node];
        GraphPin[] pins = _pins[node];
        int[] sources = _sources[node];
        for (int pin = 0; pin < pins.Length; pin++)
        {
            if (pins[pin].Kind == PinKind.Value)
            {
                ScheduleValue(sources[pin]);
                continue;
            }

            if (sources[pin] >= 0)
            {
                SchedulePose(sources[pin]);
            }

            if (pose.RunsPerInput)
            {
                _steps.Add(new GraphStep(node, pin));
            }
        }

        if (!pose.RunsPerInput)
        {
            _steps.Add(new GraphStep(node, -1));
        }

        _order.Add(node);
    }

    private void ScheduleValue(int node)
    {
        if (node < 0 || _scheduled[node])
        {
            return;
        }

        _scheduled[node] = true;
        foreach (int source in _sources[node])
        {
            ScheduleValue(source);
        }

        _values.Add(node);
    }

    /// <summary>
    /// Passes, level by level, the joints each pose is needed at from the output back to the samplers: the output needs every
    /// joint, and each node, after all the nodes reading it, passes its need on to its inputs.
    /// </summary>
    private float[]?[][] WorkOutNeeds(GraphPin[][] pins, int[][] sources, float[][] defaults, object?[] data)
    {
        int stride = body.RestPose.Stride;
        int joints = body.Skeleton.JointCount;
        float[]?[][] needs = new float[]?[PoseGraph.LodCount][];
        for (int lod = 0; lod < PoseGraph.LodCount; lod++)
        {
            float[]?[] level = new float[]?[_nodes.Count];
            foreach (int node in _order)
            {
                level[node] = new float[stride];
            }

            if (_root >= 0)
            {
                level[_root]!.AsSpan(0, joints).Fill(1);
            }

            NeedContext context = new(lod, level, sources, pins, defaults, data);
            for (int index = _order.Count - 1; index >= 0; index--)
            {
                int node = _order[index];
                if (level[node]!.AsSpan(0, joints).ContainsAnyExcept(0))
                {
                    context.Start(node);
                    ((PoseNode)_nodes[node]).Need(context);
                }
            }

            foreach (int node in _order)
            {
                if (!level[node]!.AsSpan(0, joints).ContainsAnyExcept(1))
                {
                    level[node] = null;
                }
            }

            needs[lod] = level;
        }

        return needs;
    }

    /// <summary>
    /// Plays the order through with a stack of free buffers: a node takes over the buffer of the first input it reads for the
    /// last time when it may write in place, else a free buffer or a new one; inputs read for the last time free theirs.
    /// </summary>
    private int[] AssignBuffers(int[][] sources, out int count)
    {
        int[] remaining = new int[_nodes.Count];
        foreach (int node in _order)
        {
            ForEachPose(node, -1, source => remaining[source]++);
        }

        int[] buffers = new int[_nodes.Count];
        Array.Fill(buffers, -1);
        Stack<int> free = new();
        count = 0;
        foreach (GraphStep step in _steps)
        {
            int node = step.Node;
            int taken = -1;
            if (step.Part <= 0)
            {
                taken = FindInPlace(node, step.Part, sources, remaining);
                if (taken >= 0)
                {
                    buffers[node] = buffers[taken];
                }
                else if (free.Count > 0)
                {
                    buffers[node] = free.Pop();
                }
                else
                {
                    buffers[node] = count++;
                }
            }

            ForEachPose(node, step.Part, source =>
            {
                remaining[source]--;
                if (remaining[source] == 0 && source != taken)
                {
                    free.Push(buffers[source]);
                }
            });
        }

        count = Math.Max(count, 1);
        return buffers;
    }

    /// <summary>The first input of the step read for the last time there, whose buffer the node may write in place, or -1.</summary>
    private int FindInPlace(int node, int part, int[][] sources, int[] remaining)
    {
        if (!((PoseNode)_nodes[node]).CanWriteInPlace)
        {
            return -1;
        }

        int found = -1;
        ForEachPose(node, part, source =>
        {
            if (found >= 0)
            {
                return;
            }

            int uses = 0;
            ForEachPose(node, part, other => uses += other == source ? 1 : 0);
            if (remaining[source] == uses)
            {
                found = source;
            }
        });
        return found;
    }

    /// <summary>Calls the action with the source of each linked pose pin the step reads: all of them, or the one pin of its part.</summary>
    private void ForEachPose(int node, int part, Action<int> action)
    {
        GraphPin[] pins = _pins[node];
        int[] sources = _sources[node];
        for (int pin = 0; pin < pins.Length; pin++)
        {
            bool read = part < 0 || pin == part;
            if (read && pins[pin].Kind == PinKind.Pose && sources[pin] >= 0)
            {
                action(sources[pin]);
            }
        }
    }
}
