using System.Diagnostics;
using System.Numerics;

using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Graphs.Nodes;
using FlickerVoid.EngineLegacy.Animation.Playables;
using FlickerVoid.EngineLegacy.Animation.Poses;
using FlickerVoid.EngineLegacy.Animation.Procedural;
using FlickerVoid.EngineLegacy.Animation.Skeletons;
using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Animation.Graphs;

/// <summary>
/// One character's play of a pose graph: its parameters, tags and level of detail, what plays in each scope, the nodes' memory and
/// the pose buffers. <see cref="Update"/> steps it on a frame and <see cref="Evaluate"/> works out its pose; neither allocates, and
/// characters of one graph run on any threads at once. Nodes a frame doesn't read are neither stepped nor evaluated, and keep
/// their memory until they are read again.
/// </summary>
public sealed class PoseGraphInstance
{
    private readonly PoseGraph _graph;
    private readonly PoseBuffer[] _buffers;
    private readonly PoseBuffer[] _storedPoses;
    private readonly float[] _memory;
    private readonly float[] _values;
    private readonly bool[] _active;
    private readonly ulong[] _reads;
    private readonly float[] _parameters;
    private readonly Dictionary<string, float> _extra = new(StringComparer.Ordinal);
    private readonly ScopeState[] _scopes;
    private readonly PoseBuffer?[] _held;
    private readonly object?[] _states;
    private PoseBuffer? _holding;
    private ModelPose? _model;
    private bool _changed = true;
    private readonly List<Tag> _tags = [];
    private readonly List<PassedClipEvent> _events = new(8);
    private readonly List<OpenWarp> _warps = [];
    private int _lod;
    private int _frameLod;
    private bool _onScreen = true;
    private double[]? _costs;
    private double[]? _frameCosts;
    private int[]? _writes;
    private double _totalCost;
    private PoseBuffer? _before;
    private string? _watchedId;
    private int _watched = -1;
    private PoseBuffer? _watchedPose;
    private Quaternion _turn;
    private Vector3 _move;
    private float _moveShare;
    private float _moveTotal;

    public PoseGraphInstance(PoseGraph graph)
    {
        _graph = graph;
        _buffers = new PoseBuffer[graph.BufferCount];
        for (int buffer = 0; buffer < _buffers.Length; buffer++)
        {
            _buffers[buffer] = graph.Body.CreatePose();
        }

        _storedPoses = new PoseBuffer[graph.StoredPoses.Count];
        for (int stored = 0; stored < _storedPoses.Length; stored++)
        {
            _storedPoses[stored] = graph.Body.CreatePose();
        }

        Scratch = graph.Body.CreatePose();
        PlayableScratch = graph.Body.CreatePose();
        FadeScratch = graph.Body.CreatePose();
        _memory = new float[graph.MemorySize];
        _values = new float[graph.NodeCount];
        _active = new bool[graph.NodeCount];
        _reads = new ulong[graph.NodeCount];
        _parameters = [.. graph.ParameterValues];
        _scopes = new ScopeState[graph.Scopes.Count];
        _held = new PoseBuffer?[graph.Scopes.Count];
        _states = new object?[graph.NodeCount];
    }

    public PoseGraph Graph => _graph;

    /// <summary>The level of detail from the next update on, from 0 (nearest) to <see cref="PoseGraph.LodCount"/> less one.</summary>
    public int Lod
    {
        get => _lod;
        set
        {
            int lod = Math.Clamp(value, 0, PoseGraph.LodCount - 1);
            _changed |= lod != _lod;
            _lod = lod;
        }
    }

    /// <summary>
    /// Whether anything that shapes the pose changed since the last update (what plays, a parameter, a tag, a phase, the level),
    /// so a character whose time stands still is worked out again only then.
    /// </summary>
    public bool HasChanges => _changed;

    /// <summary>The seconds of the last update.</summary>
    public float DeltaTime { get; private set; }

    /// <summary>The pose the last <see cref="Evaluate"/> gave, owned by the instance; the rest pose before the first.</summary>
    public PoseBuffer Pose => _graph.Root < 0 ? _buffers[0] : _buffers[_graph.Buffers[_graph.Root]];

    /// <summary>
    /// How the last update moved the character, in its own space: the scopes' clips whose root motion moves the character, weighed
    /// by their cross-fades; the identity when none played.
    /// </summary>
    public JointTransform RootMotion { get; private set; } = JointTransform.Identity;

    /// <summary>The character's procedural set-up on the graph's body, which the procedural nodes read; null leaves them doing nothing.</summary>
    public CharacterRig? Rig { get; set; }

    /// <summary>What the character's procedural nodes read from the world this frame, and leave for the next.</summary>
    public ProceduralInputs Inputs { get; } = new();

    /// <summary>The clips' events the last update passed, in the order it passed them.</summary>
    public IReadOnlyList<PassedClipEvent> Events => _events;

    /// <summary>The warp windows open in the last update, from the clips playing and the timelines.</summary>
    public IReadOnlyList<OpenWarp> Warps => _warps;

    /// <summary>The level of detail of this frame, fixed by its update.</summary>
    internal int FrameLod => _frameLod;

    /// <summary>Whether the character was on screen when the game last drew it, so nodes that skip off screen run; true until told.</summary>
    public bool OnScreen
    {
        get => _onScreen;
        set
        {
            _changed |= _onScreen != value;
            _onScreen = value;
        }
    }

    internal PoseBuffer Scratch { get; }

    /// <summary>The pose seen in the skeleton's space, which one procedural node at a time reads and changes.</summary>
    internal ModelPose Model => _model ??= new ModelPose(_graph.Body.Skeleton);

    internal PoseBuffer PlayableScratch { get; }

    internal List<PassedClipEvent> EventList => _events;

    internal List<OpenWarp> WarpList => _warps;

    /// <summary>The warp windows the timelines open on the character this frame, added to its clips' own.</summary>
    internal List<OpenWarp> TimelineWarps { get; } = [];

    private PoseBuffer FadeScratch { get; }

    /// <summary>Sets a parameter, by name; one the graph doesn't read is kept for the scopes' playables.</summary>
    public void SetParameter(string name, float value)
    {
        int slot = _graph.FindParameter(name);
        if (slot >= 0)
        {
            SetParameter(slot, value);
            return;
        }

        _extra.TryGetValue(name, out float held);
        _extra[name] = value;
        _changed |= held != value;
    }

    /// <summary>Sets the parameter in the slot <see cref="PoseGraph.FindParameter"/> gave.</summary>
    public void SetParameter(int slot, float value)
    {
        _changed |= _parameters[slot] != value;
        _parameters[slot] = value;
    }

    /// <summary>A parameter's value, 0 for one never set.</summary>
    public float GetParameter(string name)
    {
        int slot = _graph.FindParameter(name);
        if (slot >= 0)
        {
            return _parameters[slot];
        }

        return _extra.GetValueOrDefault(name);
    }

    /// <summary>The tags the character holds, which the motion maps and tag conditions read.</summary>
    public IReadOnlyList<Tag> Tags => _tags;

    public void AddTag(Tag tag)
    {
        if (!_tags.Contains(tag))
        {
            _tags.Add(tag);
            _changed = true;
        }
    }

    public void RemoveTag(Tag tag)
    {
        _changed |= _tags.Remove(tag);
    }

    /// <summary>Holds these tags and no others.</summary>
    public void SetTags(IReadOnlyList<Tag> tags)
    {
        if (HoldsOnly(tags))
        {
            return;
        }

        _tags.Clear();
        _changed = true;
        for (int index = 0; index < tags.Count; index++)
        {
            AddTag(tags[index]);
        }
    }

    private bool HoldsOnly(IReadOnlyList<Tag> tags)
    {
        if (tags.Count != _tags.Count)
        {
            return false;
        }

        for (int index = 0; index < tags.Count; index++)
        {
            if (!_tags.Contains(tags[index]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Whether the character holds the tag or one below it.</summary>
    public bool HasTag(Tag tag)
    {
        foreach (Tag held in _tags)
        {
            if (held.MatchesTag(tag))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Plays the playable in the scope from its start, cross-fading over <paramref name="fade"/> seconds from what played there.</summary>
    public void Play(string scope, Playable playable, float fade = 0, FadeCurve curve = FadeCurve.Ease)
    {
        int index = FindScopeIndex(scope);
        Change(index, playable, fade);
        _scopes[index].Curve = curve;
    }

    /// <summary>Whether what plays in the scope has played to its end, as a clip played once does; true when nothing plays there.</summary>
    public bool IsDone(string scope)
    {
        int index = FindScopeIndex(scope);
        ref ScopeState state = ref _scopes[index];
        if (state.Current is not { } current)
        {
            return true;
        }

        return current.IsDone(in state.CurrentState);
    }

    /// <summary>What plays in the scope now, the last played, or null when nothing does.</summary>
    internal Playable? GetPlaying(string scope)
    {
        int index = FindScopeIndex(scope);
        return _scopes[index].Current;
    }

    /// <summary>The play of what plays in the scope now.</summary>
    internal SamplerState GetPlayState(string scope)
    {
        int index = FindScopeIndex(scope);
        return _scopes[index].CurrentState;
    }

    /// <summary>Puts the play of what plays in the scope where a save left it.</summary>
    internal void SetPlayState(string scope, SamplerState play)
    {
        int index = FindScopeIndex(scope);
        _scopes[index].CurrentState = play;
        _changed = true;
    }

    /// <summary>Stops what plays in the scope, fading over <paramref name="fade"/> seconds to the rest pose.</summary>
    public void Stop(string scope, float fade = 0)
    {
        int index = FindScopeIndex(scope);
        Change(index, null, fade);
        _scopes[index].Curve = FadeCurve.Ease;
    }

    /// <summary>The phase of what plays in the scope: the share of a blend space's cycle played, or an unsynced one's seconds.</summary>
    public float GetPhase(string scope)
    {
        int index = FindScopeIndex(scope);
        return _scopes[index].CurrentState.Phase;
    }

    internal float GetPhase(int scope) => _scopes[scope].CurrentState.Phase;

    /// <summary>Puts what plays in the scope at the phase, as a scrub of a blend space's phases does, so the next update shows it.</summary>
    public void SetPhase(string scope, float phase)
    {
        int index = FindScopeIndex(scope);
        ref ScopeState state = ref _scopes[index];
        _changed |= state.CurrentState.Phase != phase;
        state.CurrentState.Phase = phase;
    }

    /// <summary>How many times a scope's time was set: each is a cut, after which motion carried from frame to frame, such as a jiggle chain's swing, starts again.</summary>
    public int Cuts { get; private set; }

    /// <summary>The seconds into what plays in the scope.</summary>
    public float GetTime(string scope)
    {
        int index = FindScopeIndex(scope);
        return _scopes[index].CurrentState.Time;
    }

    /// <summary>Puts what plays in the scope at <paramref name="seconds"/> into it, as a scrub of a clip does, so the next update plays on from there; a cut.</summary>
    public void SetTime(string scope, float seconds)
    {
        int index = FindScopeIndex(scope);
        ref ScopeState state = ref _scopes[index];
        _changed |= state.CurrentState.Time != seconds;
        state.CurrentState.Time = seconds;
        Cuts++;
    }

    /// <summary>Steps the graph on by <paramref name="seconds"/>: the scopes, the values, and the nodes the output reads this frame.</summary>
    public void Update(float seconds)
    {
        _changed = false;
        DeltaTime = seconds;
        _frameLod = _lod;
        _events.Clear();
        _warps.Clear();
        _turn = default;
        _move = Vector3.Zero;
        _moveTotal = 0;
        PlayableContext playables = new(this);
        for (int scope = 0; scope < _scopes.Length; scope++)
        {
            StepScope(ref _scopes[scope], seconds, playables);
        }

        _warps.AddRange(TimelineWarps);

        RootMotion = FinishRootMotion();

        foreach (int node in _graph.ValueOrder)
        {
            NodeContext context = new(this, node, -1);
            _values[node] = _graph.ValueNodes[node]!.Evaluate(context);
        }

        Array.Clear(_active);
        Array.Clear(_reads);
        int root = _graph.Root;
        if (root < 0)
        {
            return;
        }

        _active[root] = true;
        int[] order = _graph.Order;
        for (int index = order.Length - 1; index >= 0; index--)
        {
            int node = order[index];
            if (_active[node])
            {
                NodeContext context = new(this, node, -1);
                _graph.PoseNodes[node]!.Update(context);
            }
        }
    }

    /// <summary>Whether each node's work is timed and the joints each procedural node changes counted, for the setup editor; off in the game.</summary>
    public bool MeasuresCost { get; set; }

    /// <summary>The node whose pose is kept as it is worked out each frame, by id, as the setup editor shows the pose on a wire; null for none.</summary>
    public string? WatchedNode
    {
        get => _watchedId;
        set
        {
            _watchedId = value;
            _watched = -1;
            if (value is not null && _graph.Ids.TryGetValue(value, out int node) && _graph.PoseNodes[node] is { } pose)
            {
                _watched = pose is OutputNode ? _graph.Root : node;
            }
        }
    }

    /// <summary>The watched node's pose on the last frame it was worked out; null while none is watched or before it ran.</summary>
    public PoseBuffer? WatchedPose => _watched >= 0 ? _watchedPose : null;

    /// <summary>Works out the pose from the nodes the last update read, inputs first, and gives it.</summary>
    public PoseBuffer Evaluate()
    {
        if (MeasuresCost)
        {
            EvaluateMeasured();
            return Pose;
        }

        foreach (GraphStep step in _graph.Steps)
        {
            if (_active[step.Node])
            {
                NodeContext context = new(this, step.Node, step.Part);
                _graph.PoseNodes[step.Node]!.Evaluate(context);
                if (step.Node == _watched)
                {
                    Watch(step.Node);
                }
            }
        }

        return Pose;
    }

    /// <summary>Tells what the node of that id did on the last frame; an empty report for an id the graph hasn't.</summary>
    public void Report(string id, NodeReport report)
    {
        report.Clear();
        if (!_graph.Ids.TryGetValue(id, out int node))
        {
            return;
        }

        GraphNode graphNode = _graph.Nodes[node];
        if (graphNode is OutputNode)
        {
            report.Ran = _graph.Root >= 0;
            report.Seconds = _totalCost;
            report.Writes = report.Ran ? CountNeeded(_graph.Root) : 0;
            return;
        }

        if (_graph.ValueNodes[node] is not null)
        {
            report.Ran = Array.IndexOf(_graph.ValueOrder, node) >= 0;
            report.Value = _values[node];
        }
        else
        {
            report.Ran = _active[node];
            report.Seconds = _costs?[node] ?? 0;
            report.Writes = CountWrites(node);
        }

        GraphPin[] pins = _graph.Pins[node];
        for (int pin = 0; pin < pins.Length; pin++)
        {
            if (IsRead(node, pin))
            {
                report.Reads.Add(pins[pin].Name);
            }
        }

        if (report.Ran)
        {
            NodeContext context = new(this, node, -1);
            graphNode.Report(context, report);
        }
    }

    /// <summary>Keeps the last pose under a name the graph's stored pose nodes give.</summary>
    public void StorePose(string name)
    {
        int slot = -1;
        for (int stored = 0; stored < _graph.StoredPoses.Count; stored++)
        {
            if (_graph.StoredPoses[stored] == name)
            {
                slot = stored;
            }
        }

        if (slot < 0)
        {
            throw new ArgumentException($"The pose graph stores no pose named {name}.", nameof(name));
        }

        _storedPoses[slot].CopyFrom(Pose);
        _changed = true;
    }

    public PoseGraphSnapshot Snapshot()
    {
        float[][] stored = new float[_storedPoses.Length][];
        for (int slot = 0; slot < stored.Length; slot++)
        {
            stored[slot] = _storedPoses[slot].Data.ToArray();
        }

        return new PoseGraphSnapshot
        {
            Graph = _graph,
            Memory = [.. _memory],
            Values = [.. _values],
            Active = [.. _active],
            Reads = [.. _reads],
            Parameters = [.. _parameters],
            Extra = new Dictionary<string, float>(_extra, StringComparer.Ordinal),
            Scopes = [.. _scopes],
            Tags = [.. _tags],
            StoredPoses = stored,
            HeldPoses = [.. _held.Select(static held => held?.Data.ToArray())],
            Lod = _lod,
            FrameLod = _frameLod,
            DeltaTime = DeltaTime,
        };
    }

    /// <summary>Puts back a snapshot of this graph, so the next updates play on exactly as they did after it was taken.</summary>
    public void Restore(PoseGraphSnapshot snapshot)
    {
        if (!ReferenceEquals(snapshot.Graph, _graph))
        {
            throw new ArgumentException("The snapshot is of another pose graph.", nameof(snapshot));
        }

        snapshot.Memory.CopyTo(_memory, 0);
        Array.Clear(_states);
        snapshot.Values.CopyTo(_values, 0);
        snapshot.Active.CopyTo(_active, 0);
        snapshot.Reads.CopyTo(_reads, 0);
        snapshot.Parameters.CopyTo(_parameters, 0);
        snapshot.Scopes.CopyTo(_scopes, 0);
        _extra.Clear();
        foreach ((string name, float value) in snapshot.Extra)
        {
            _extra.Add(name, value);
        }

        _tags.Clear();
        _tags.AddRange(snapshot.Tags);
        for (int slot = 0; slot < _storedPoses.Length; slot++)
        {
            snapshot.StoredPoses[slot].CopyTo(_storedPoses[slot].Data);
        }

        for (int scope = 0; scope < _held.Length; scope++)
        {
            if (snapshot.HeldPoses[scope] is { } held)
            {
                _held[scope] ??= _graph.Body.CreatePose();
                held.CopyTo(_held[scope]!.Data);
            }
        }

        _lod = snapshot.Lod;
        _changed = true;
        _frameLod = snapshot.FrameLod;
        DeltaTime = snapshot.DeltaTime;
    }

    private void EvaluateMeasured()
    {
        long start = Stopwatch.GetTimestamp();
        _costs ??= new double[_graph.NodeCount];
        _frameCosts ??= new double[_graph.NodeCount];
        _writes ??= new int[_graph.NodeCount];
        Array.Clear(_frameCosts);
        foreach (GraphStep step in _graph.Steps)
        {
            if (!_active[step.Node])
            {
                continue;
            }

            PoseNode node = _graph.PoseNodes[step.Node]!;
            bool changes = node is ProceduralNode;
            if (changes)
            {
                _before ??= _graph.Body.CreatePose();
                _before.CopyFrom(GetPinPose(step.Node, 0));
            }

            long began = Stopwatch.GetTimestamp();
            NodeContext context = new(this, step.Node, step.Part);
            node.Evaluate(context);
            _frameCosts[step.Node] += Stopwatch.GetElapsedTime(began).TotalSeconds;
            if (changes)
            {
                _writes[step.Node] = CountChanged(_before!, GetOutput(step.Node));
            }

            if (step.Node == _watched)
            {
                Watch(step.Node);
            }
        }

        for (int node = 0; node < _costs.Length; node++)
        {
            _costs[node] = _active[node] ? Average(_costs[node], _frameCosts[node]) : 0;
        }

        _totalCost = Average(_totalCost, Stopwatch.GetElapsedTime(start).TotalSeconds);
    }

    /// <summary>A running average that follows the last frames, starting at the first.</summary>
    private static double Average(double previous, double now) => previous <= 0 ? now : previous + ((now - previous) * 0.1);

    private static int CountChanged(PoseBuffer before, PoseBuffer after)
    {
        int changed = 0;
        for (int joint = 0; joint < before.JointCount; joint++)
        {
            JointTransform was = before.GetJoint(joint);
            JointTransform now = after.GetJoint(joint);
            bool turned = MathF.Abs(Quaternion.Dot(was.Rotation, now.Rotation)) < 1 - 1e-7f;
            bool moved = Vector3.DistanceSquared(was.Translation, now.Translation) > 1e-10f;
            if (turned || moved)
            {
                changed++;
            }
        }

        return changed;
    }

    /// <summary>The joints a pose node's pose was needed at on the frame's level, or for a procedural node the joints it changed while measured.</summary>
    private int CountWrites(int node)
    {
        if (_graph.Nodes[node] is ProceduralNode)
        {
            return _writes?[node] ?? 0;
        }

        return CountNeeded(node);
    }

    private int CountNeeded(int node)
    {
        int joints = _graph.Body.Skeleton.JointCount;
        float[]? need = _graph.Needs[_frameLod][node];
        if (need is null)
        {
            return joints;
        }

        int count = 0;
        for (int joint = 0; joint < joints; joint++)
        {
            if (need[joint] > 0)
            {
                count++;
            }
        }

        return count;
    }

    private void Watch(int node)
    {
        _watchedPose ??= _graph.Body.CreatePose();
        _watchedPose.CopyFrom(GetOutput(node));
    }

    /// <summary>The scope's play, as a scope node reports it.</summary>
    internal ref readonly ScopeState GetScope(int index) => ref _scopes[index];

    /// <summary>The value the node of that id gave in the last update.</summary>
    internal float GetValue(string id) => _values[_graph.Ids[id]];

    internal PoseBuffer GetOutput(int node) => _buffers[_graph.Buffers[node]];

    internal PoseBuffer GetPinPose(int node, int pin)
    {
        int source = _graph.GetSource(node, pin);
        if (source < 0)
        {
            return _graph.Body.RestPose;
        }

        return _buffers[_graph.Buffers[source]];
    }

    internal float GetPinValue(int node, int pin)
    {
        int source = _graph.GetSource(node, pin);
        if (source < 0)
        {
            return _graph.GetDefault(node, pin);
        }

        return _values[source];
    }

    internal Span<float> GetMemory(int node) => _memory.AsSpan(_graph.MemoryOffsets[node], _graph.Nodes[node].MemorySize);

    internal float GetParameter(int slot) => _parameters[slot];

    internal PoseBuffer GetStoredPose(int slot) => _storedPoses[slot];

    internal bool IsRead(int node, int pin) => (_reads[node] & (1UL << pin)) != 0;

    internal void Read(int node, int pin)
    {
        _reads[node] |= 1UL << pin;
        int source = _graph.GetSource(node, pin);
        if (source >= 0)
        {
            _active[source] = true;
        }
    }

    internal void ReadAll(int node)
    {
        GraphPin[] pins = _graph.Pins[node];
        for (int pin = 0; pin < pins.Length; pin++)
        {
            if (pins[pin].Kind == PinKind.Pose)
            {
                Read(node, pin);
            }
        }
    }

    /// <summary>Writes what plays in the scope, cross-faded from what played before while the fade lasts; the rest pose when nothing does.</summary>
    internal void SampleScope(int index, PoseBuffer output, ReadOnlySpan<float> need)
    {
        ref ScopeState scope = ref _scopes[index];
        PlayableContext context = new(this);
        if (scope.Current is null)
        {
            output.CopyFrom(_graph.Body.RestPose);
        }
        else
        {
            scope.Current.Sample(in scope.CurrentState, output, need, context);
        }

        float weight = FadeWeight(in scope);
        if (scope.FromHeld)
        {
            PoseMath.Blend(_held[index]!, output, weight, output);
            return;
        }

        if (scope.Previous is null)
        {
            return;
        }

        scope.Previous.Sample(in scope.PreviousState, FadeScratch, need, context);
        PoseMath.Blend(FadeScratch, output, weight, output);
    }

    /// <summary>
    /// Plays the playable in the scope, cross-fading from what played; during a fade, or into a scope where nothing played, the
    /// fade is from the pose shown now, held, so the change never jumps.
    /// </summary>
    private void Change(int index, Playable? playable, float fade)
    {
        _changed = true;
        ref ScopeState state = ref _scopes[index];
        if (fade <= 0)
        {
            state.Previous = null;
            state.PreviousState = default;
            state.FromHeld = false;
        }
        else if (state.Current is not null && state.Previous is null && !state.FromHeld)
        {
            state.Previous = state.Current;
            state.PreviousState = state.CurrentState;
            state.Fade = fade;
            state.Faded = 0;
        }
        else
        {
            Hold(index);
            state.Previous = null;
            state.PreviousState = default;
            state.FromHeld = true;
            state.Fade = fade;
            state.Faded = 0;
        }

        state.Current = playable;
        state.CurrentState = default;
    }

    /// <summary>The share of the cross-fade gone, along its curve.</summary>
    private static float FadeWeight(in ScopeState scope)
    {
        float amount = scope.Faded / scope.Fade;
        if (scope.Curve == FadeCurve.Linear)
        {
            return Math.Clamp(amount, 0, 1);
        }

        return Ease.InOut(amount);
    }

    /// <summary>Keeps the pose the scope shows now, every joint of it, as the pose its next cross-fade starts from.</summary>
    private void Hold(int index)
    {
        _held[index] ??= _graph.Body.CreatePose();
        _holding ??= _graph.Body.CreatePose();
        SampleScope(index, _holding, default);
        _held[index]!.CopyFrom(_holding);
    }

    /// <summary>Steps what plays in the scope and, while a cross-fade lasts, what played before, each moving the character by its share.</summary>
    private void StepScope(ref ScopeState scope, float seconds, PlayableContext context)
    {
        float share = 1;
        if (scope.Previous is not null || scope.FromHeld)
        {
            // A fade runs on whichever way the clips play.
            scope.Faded += MathF.Abs(seconds);
            share = FadeWeight(in scope);
        }

        _moveShare = share;
        scope.Current?.Step(ref scope.CurrentState, seconds, context);
        if (scope.FromHeld)
        {
            scope.FromHeld = scope.Faded < scope.Fade;
            return;
        }

        if (scope.Previous is null)
        {
            return;
        }

        _moveShare = 1 - share;
        scope.Previous.Step(ref scope.PreviousState, seconds, context);
        if (scope.Faded >= scope.Fade)
        {
            scope.Previous = null;
            scope.PreviousState = default;
        }
    }

    /// <summary>Replaces how this update moves the character, as a warp does from its node's update.</summary>
    internal void SetRootMotion(in JointTransform motion) => RootMotion = motion;

    /// <summary>The node's own object for this character, made the first time it is asked for and dropped when a snapshot is restored.</summary>
    internal T GetState<T>(int node, Func<T> create)
        where T : class
    {
        if (_states[node] is not T state)
        {
            state = create();
            _states[node] = state;
        }

        return state;
    }

    internal void AddRootMotion(in JointTransform motion)
    {
        Quaternion turn = motion.Rotation;
        if (turn.W < 0)
        {
            turn = -turn;
        }

        _turn += turn * _moveShare;
        _move += motion.Translation * _moveShare;
        _moveTotal += _moveShare;
    }

    /// <summary>The moves added this update as one, the share no clip moved standing still.</summary>
    private JointTransform FinishRootMotion()
    {
        if (_moveTotal <= 0)
        {
            return JointTransform.Identity;
        }

        // Shares past one (scopes moving the character at once) are averaged, the turn and the move alike.
        float still = MathF.Max(0, 1 - _moveTotal);
        Quaternion turn = _turn + (Quaternion.Identity * still);
        Quaternion whole = Quaternion.Normalize(turn);
        Vector3 move = _move / MathF.Max(1, _moveTotal);
        return new JointTransform(whole, move, Vector3.One);
    }

    private int FindScopeIndex(string name)
    {
        for (int scope = 0; scope < _scopes.Length; scope++)
        {
            if (_graph.Scopes[scope] == name)
            {
                return scope;
            }
        }

        throw new ArgumentException($"The pose graph has no scope named {name}.", nameof(name));
    }
}
