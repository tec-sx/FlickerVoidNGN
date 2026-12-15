using System;
using System.Collections.Generic;
using System.IO;
using Straylight.Framework.Gameplay.Animation.Graphs.Nodes;
using Straylight.Framework.Gameplay.Animation.Logic;
using Straylight.Framework.Gameplay.Animation.Skeletons;
using Straylight.Framework.Gameplay.Animation.Timelines;
using Straylight.Framework.Gameplay.Animation.Traits;

namespace Straylight.Framework.Gameplay.Animation.Graphs;

/// <summary>
/// Compiles a pose graph file for a body: checks its nodes and links, fuses chains of blends, orders the nodes inputs first,
/// works out the joints each pose is needed at for each level of detail, and assigns pose buffers by playing the order through,
/// each node writing into the buffer of an input read for the last time there when it can, after the DICE animation graph talk.
/// </summary>
internal sealed class PoseGraphCompiler
{
    private readonly PoseGraphFile _file;
    private readonly Body _body;
    private readonly IAnimationAssets _assets;
    /// <summary>The most pins a node takes, so a frame's reads fit one flag each in 64 bits.</summary>
    private const int MostPins = 64;

    /// <summary>The most blends fused into one node, so its poses and weights fit the pins.</summary>
    private const int LongestChain = 31;

    private readonly List<GraphNode> _nodes = new List<GraphNode>();
    private readonly List<GraphPin[]> _pins = new List<GraphPin[]>();
    private readonly List<int[]> _sources = new List<int[]>();
    private readonly Dictionary<string, int> _ids = new Dictionary<string, int>(StringComparer.Ordinal);
    private readonly List<GraphStep> _steps = new List<GraphStep>();
    private readonly List<int> _order = new List<int>();
    private readonly List<int> _values = new List<int>();
    private bool[] _reachable = Array.Empty<bool>();
    private bool[] _scheduled = Array.Empty<bool>();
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
        GraphCompileContext context = new GraphCompileContext(_body, _assets, _file.Scopes);
        object?[] data = CompileNodes(context);
        int[] offsets = PlaceMemory(out int memorySize);
        Schedule();
        GraphPin[][] pins = _pins.ToArray();
        int[][] sources = _sources.ToArray();
        float[]?[][] needs = WorkOutNeeds(pins, sources, defaults, data);
        int[] buffers = AssignBuffers(sources, out int bufferCount);
        GraphNode[] nodes = _nodes.ToArray();
        PoseNode?[] poseNodes = new PoseNode?[nodes.Length];
        ValueNode?[] valueNodes = new ValueNode?[nodes.Length];
        bool standsFeet = false;
        for (int node = 0; node < nodes.Length; node++)
        {
            poseNodes[node] = nodes[node] as PoseNode;
            valueNodes[node] = nodes[node] as ValueNode;
            if (nodes[node] is FeetNode)
            {
                standsFeet = true;
            }
        }

        int[] traitLods;
        bool[] traitsOffScreen;
        FindTraitNeeds(out traitLods, out traitsOffScreen);

        return new PoseGraph
        {
            Body = _body,
            BufferCount = bufferCount,
            Parameters = context.Parameters.ToArray(),
            Scopes = _file.Scopes.ToArray(),
            StoredPoses = context.StoredPoses.ToArray(),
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
            Steps = _steps.ToArray(),
            Order = _order.ToArray(),
            ValueOrder = _values.ToArray(),
            Root = _root,
            ParameterValues = context.ParameterValues.ToArray(),
            Ids = _ids,
            ScalesJoints = context.ScalesJoints,
            StandsFeet = standsFeet,
            TraitLods = traitLods,
            TraitsOffScreen = traitsOffScreen,
            Machines = CompileMachines(),
            SetupParameters = new Dictionary<string, SetupParameter>(_file.Parameters, StringComparer.Ordinal),
            Timelines = CompileTimelines(),
        };
    }

    /// <summary>
    /// By trait slot, the farthest level of detail the reachable nodes needing the trait run at (-1 where none does), and whether
    /// one of them runs off screen; throws for a node needing a trait that is not registered.
    /// </summary>
    private void FindTraitNeeds(out int[] lods, out bool[] offScreen)
    {
        int size = 0;
        for (int node = 0; node < _nodes.Count; node++)
        {
            AnimationTrait? trait = _nodes[node].NeededTrait;
            if (!_reachable[node] || trait is null)
            {
                continue;
            }

            if (trait.Slot < 0)
            {
                throw new InvalidDataException("The pose graph's node " + _nodes[node].Id + " needs the trait " + trait.Name + ", which is not registered.");
            }

            size = Math.Max(size, trait.Slot + 1);
        }

        if (size == 0)
        {
            lods = Array.Empty<int>();
            offScreen = Array.Empty<bool>();
            return;
        }

        lods = new int[size];
        offScreen = new bool[size];
        Array.Fill(lods, -1);
        for (int node = 0; node < _nodes.Count; node++)
        {
            AnimationTrait? trait = _nodes[node].NeededTrait;
            if (!_reachable[node] || trait is null)
            {
                continue;
            }

            int farthest = PoseGraph.LodCount - 1;
            bool runsOffScreen = true;
            ProceduralNode? procedural = _nodes[node] as ProceduralNode;
            if (procedural is not null)
            {
                farthest = procedural.FarthestLod;
                runsOffScreen = !procedural.SkipOffScreen;
            }

            int slot = trait.Slot;
            lods[slot] = Math.Max(lods[slot], farthest);
            offScreen[slot] |= runsOffScreen;
        }
    }

    private Dictionary<string, Timeline> CompileTimelines()
    {
        Dictionary<string, Timeline> timelines = new Dictionary<string, Timeline>(StringComparer.Ordinal);
        foreach (KeyValuePair<string, TimelineFile> pair in _file.Timelines)
        {
            string name = pair.Key;
            TimelineFile timeline = pair.Value;
            timelines[name] = Timeline.Compile(name, timeline, _file.Scopes, _file.Nodes);
        }

        return timelines;
    }

    private StateMachine[] CompileMachines()
    {
        List<StateMachine> machines = new List<StateMachine>();
        HashSet<string> scopes = new HashSet<string>(StringComparer.Ordinal);
        foreach (KeyValuePair<string, SetupMachine> pair in _file.Machines)
        {
            string name = pair.Key;
            SetupMachine machine = pair.Value;
            StateMachine compiled = StateMachine.Compile(name, machine, _file.Scopes);
            if (!scopes.Add(compiled.Scope))
            {
                throw new InvalidDataException("Machines share the scope " + compiled.Scope + "; each machine plays into a scope of its own.");
            }

            machines.Add(compiled);
        }

        return machines.ToArray();
    }

    private void IndexNodes()
    {
        foreach (GraphNode node in _file.Nodes)
        {
            if (string.IsNullOrEmpty(node.Id))
            {
                throw new InvalidDataException("The pose graph has a node without an id.");
            }

            if (!_ids.TryAdd(node.Id, _nodes.Count))
            {
                throw new InvalidDataException("The pose graph names the node " + node.Id + " twice.");
            }

            IReadOnlyList<GraphPin> inputs = node.GetInputs(_assets);
            GraphPin[] pins = new GraphPin[inputs.Count];
            for (int pin = 0; pin < pins.Length; pin++)
            {
                pins[pin] = inputs[pin];
            }

            if (pins.Length > MostPins)
            {
                throw new InvalidDataException("The pose graph's node " + node.Id + " has " + pins.Length + " pins; a node takes at most " + MostPins + ".");
            }

            if (node is ValueNode && HasPosePin(pins))
            {
                throw new InvalidDataException("The pose graph's node " + node.Id + " gives a value but takes a pose; a value node takes values only.");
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
        foreach (GraphLink link in _file.Links)
        {
            if (!_ids.TryGetValue(link.From, out int from))
            {
                throw new InvalidDataException("The pose graph links " + link.From + ", which isn't one of its nodes, to " + link.To + ".");
            }

            if (!_ids.TryGetValue(link.To, out int to))
            {
                throw new InvalidDataException("The pose graph links " + link.From + " to " + link.To + ", which isn't one of its nodes.");
            }

            if (_nodes[from] is OutputNode)
            {
                throw new InvalidDataException("The pose graph links its output node " + link.From + " to " + link.To + "; nothing takes the output's pose.");
            }

            int pin = FindPin(_pins[to], link.Input);
            if (pin < 0)
            {
                throw new InvalidDataException("The pose graph links " + link.From + " to the node " + link.To + ", which has no pin " + link.Input + ".");
            }

            PinKind taken = _pins[to][pin].Kind;
            if (_nodes[from].Output != taken)
            {
                string given = taken == PinKind.Pose ? "value" : "pose";
                string kind = taken == PinKind.Pose ? "pose" : "value";
                throw new InvalidDataException("The pose graph links the " + given + " of " + link.From + " to the " + kind + " pin " + link.Input + " of " + link.To + ".");
            }

            if (_sources[to][pin] >= 0)
            {
                throw new InvalidDataException("The pose graph has two links into the pin " + link.Input + " of " + link.To + ".");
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
            throw new InvalidDataException("The pose graph has " + count + " output nodes; it takes one.");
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
            throw new InvalidDataException("The pose graph loops through the node " + _nodes[node].Id + ".");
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

    private static bool HasPosePin(GraphPin[] pins)
    {
        foreach (GraphPin pin in pins)
        {
            if (pin.Kind == PinKind.Pose)
            {
                return true;
            }
        }

        return false;
    }

    private static int FindPin(GraphPin[] pins, string name)
    {
        for (int pin = 0; pin < pins.Length; pin++)
        {
            if (pins[pin].Name == name)
            {
                return pin;
            }
        }

        return -1;
    }

    private void Fuse(int head, bool[] folded)
    {
        List<int> chain = new List<int>();
        chain.Add(head);
        int inner = _sources[head][BlendNode.A];
        while (inner >= 0 && folded[inner] && chain.Count < LongestChain)
        {
            chain.Add(inner);
            inner = _sources[inner][BlendNode.A];
        }

        chain.Reverse();
        List<int> sources = new List<int>();
        sources.Add(_sources[chain[0]][BlendNode.A]);
        List<int> weightSources = new List<int>();
        List<float> weights = new List<float>();
        foreach (int blend in chain)
        {
            sources.Add(_sources[blend][BlendNode.B]);
            weightSources.Add(_sources[blend][BlendNode.WeightPin]);
            weights.Add(((BlendNode)_nodes[blend]).Weight);
        }

        FusedBlendNode fused = new FusedBlendNode(_nodes[head].Id, weights);
        _nodes[head] = fused;
        IReadOnlyList<GraphPin> pins = fused.GetInputs(_assets);
        GraphPin[] fusedPins = new GraphPin[pins.Count];
        for (int pin = 0; pin < fusedPins.Length; pin++)
        {
            fusedPins[pin] = pins[pin];
        }

        _pins[head] = fusedPins;
        sources.AddRange(weightSources);
        _sources[head] = sources.ToArray();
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
        int stride = _body.RestPose.Stride;
        int joints = _body.Skeleton.JointCount;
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

            NeedContext context = new NeedContext(lod, level, sources, pins, defaults, data);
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
        Span<int> poses = stackalloc int[MostPins];
        foreach (int node in _order)
        {
            int read = GetPoseSources(node, -1, poses);
            for (int pose = 0; pose < read; pose++)
            {
                remaining[poses[pose]]++;
            }
        }

        int[] buffers = new int[_nodes.Count];
        Array.Fill(buffers, -1);
        Stack<int> free = new Stack<int>();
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

            int stepRead = GetPoseSources(node, step.Part, poses);
            for (int pose = 0; pose < stepRead; pose++)
            {
                int source = poses[pose];
                remaining[source]--;
                if (remaining[source] == 0 && source != taken)
                {
                    free.Push(buffers[source]);
                }
            }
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

        Span<int> poses = stackalloc int[MostPins];
        int read = GetPoseSources(node, part, poses);
        for (int first = 0; first < read; first++)
        {
            int source = poses[first];
            int uses = 0;
            for (int other = 0; other < read; other++)
            {
                if (poses[other] == source)
                {
                    uses++;
                }
            }

            if (remaining[source] == uses)
            {
                return source;
            }
        }

        return -1;
    }

    /// <summary>The source of each linked pose pin the step reads (all of them, or the one pin of its part), in pin order; returns how many.</summary>
    private int GetPoseSources(int node, int part, Span<int> found)
    {
        GraphPin[] pins = _pins[node];
        int[] sources = _sources[node];
        int count = 0;
        for (int pin = 0; pin < pins.Length; pin++)
        {
            bool read = part < 0 || pin == part;
            if (read && pins[pin].Kind == PinKind.Pose && sources[pin] >= 0)
            {
                found[count] = sources[pin];
                count++;
            }
        }

        return count;
    }

    public PoseGraphCompiler(PoseGraphFile file, Body body, IAnimationAssets assets)
    {
        _file = file;
        _body = body;
        _assets = assets;
    }
}
