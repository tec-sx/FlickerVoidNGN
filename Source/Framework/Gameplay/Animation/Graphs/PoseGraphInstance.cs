using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Playables;
using Straylight.Framework.Gameplay.Animation.Poses;
using Straylight.Framework.Gameplay.Animation.Procedural;
using Straylight.Framework.Gameplay.Animation.Skeletons;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Animation.Graphs;

/// <summary>
/// One actor's play of a pose graph: its parameters, tags and level of detail, what plays in each scope, the nodes' memory and
/// the pose buffers. <see cref="Update"/> steps it on a frame and <see cref="Evaluate"/> works out its pose; neither allocates, and
/// actors of one graph run on any threads at once. Nodes a frame doesn't read are neither stepped nor evaluated, and keep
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
    private readonly Dictionary<string, float> _extra = new Dictionary<string, float>(StringComparer.Ordinal);
    private readonly ScopeState[] _scopes;
    private readonly PoseBuffer?[] _held;
    private readonly object?[] _states;
    private PoseBuffer? _holding;
    private ModelPose? _model;
    private bool _changed = true;
    private readonly List<Tag> _tags = new List<Tag>();
    private readonly List<PassedClipEvent> _events = new List<PassedClipEvent>(8);
    private readonly List<OpenWarp> _warps = new List<OpenWarp>();
    private int _lod;
    private int _frameLod;
    private bool _onScreen = true;
    private Quaternion _turn;
    private Vector3 _move;
    private float _moveShare;
    private float _moveTotal;
    private float _sinceEvaluated;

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
        _parameters = (float[])graph.ParameterValues.Clone();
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
    /// so an actor whose time stands still is worked out again only then.
    /// </summary>
    public bool HasChanges => _changed;

    /// <summary>The seconds of the last update; while the pose is worked out, those since it last was.</summary>
    public float DeltaTime { get; private set; }

    /// <summary>The pose the last <see cref="Evaluate"/> gave, owned by the instance; the rest pose before the first.</summary>
    public PoseBuffer Pose
    {
        get
        {
            return _graph.Root < 0 ? _buffers[0] : _buffers[_graph.Buffers[_graph.Root]];
        }
    }

    /// <summary>
    /// How the last update moved the actor, in its own space: the scopes' clips whose root motion moves the actor, weighed
    /// by their cross-fades; the identity when none played.
    /// </summary>
    public JointTransform RootMotion { get; private set; } = JointTransform.Identity;

    /// <summary>The actor's procedural set-up on the graph's body, which the procedural nodes read; null leaves them doing nothing.</summary>
    public ActorRig? Rig;

    /// <summary>What the actor's procedural nodes read from the world this frame, and leave for the next.</summary>
    public readonly ProceduralInputs Inputs = new ProceduralInputs();

    /// <summary>The clips' events the last update passed, in the order it passed them.</summary>
    public IReadOnlyList<PassedClipEvent> Events => _events;

    /// <summary>The warp windows open in the last update, from the clips playing and the timelines.</summary>
    public IReadOnlyList<OpenWarp> Warps => _warps;

    /// <summary>The level of detail of this frame, fixed by its update.</summary>
    internal int FrameLod => _frameLod;

    /// <summary>Whether the actor was on screen when the game last drew it, so nodes that skip off screen run; true until told.</summary>
    public bool OnScreen
    {
        get => _onScreen;
        set
        {
            _changed |= _onScreen != value;
            _onScreen = value;
        }
    }

    internal readonly PoseBuffer Scratch;

    /// <summary>The pose seen in the skeleton's space, which one procedural node at a time reads and changes.</summary>
    internal ModelPose Model
    {
        get
        {
            if (_model is null)
            {
                _model = new ModelPose(_graph.Body.Skeleton);
            }

            return _model;
        }
    }

    internal readonly PoseBuffer PlayableScratch;

    internal List<PassedClipEvent> EventList => _events;

    internal List<OpenWarp> WarpList => _warps;

    /// <summary>The warp windows the timelines open on the actor this frame, added to its clips' own.</summary>
    internal readonly List<OpenWarp> TimelineWarps = new List<OpenWarp>();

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

        float held;
        _extra.TryGetValue(name, out held);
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

    /// <summary>The game's tags on the entities, which the actor's own are read from; null reads only those the instance holds.</summary>
    public TagTable? EntityTags;

    /// <summary>The entity whose tags the actor reads.</summary>
    public Entity Owner;

    /// <summary>The game's tags, by which a held tag is found to be under another.</summary>
    public TagRegistry? Registry;

    /// <summary>The tags the instance holds beside the entity's, such as a timeline's motion tag while it plays.</summary>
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

    /// <summary>Whether the actor holds the tag or one below it: in the game's tag table, or among those its timelines give it.</summary>
    public bool HasTag(Tag tag)
    {
        if (EntityTags is not null && EntityTags.Has(Owner, tag))
        {
            return true;
        }

        for (int index = 0; index < _tags.Count; index++)
        {
            Tag held = _tags[index];
            if (held == tag || (Registry is not null && Registry.IsA(held, tag)))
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
        Playable? current = state.Current;
        if (current is null)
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

    internal float GetPhase(int scope)
    {
        return _scopes[scope].CurrentState.Phase;
    }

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
        _sinceEvaluated += seconds;
        _frameLod = _lod;
        _events.Clear();
        _warps.Clear();
        _turn = default;
        _move = Vector3.Zero;
        _moveTotal = 0;
        PlayableContext playables = new PlayableContext(this);
        for (int scope = 0; scope < _scopes.Length; scope++)
        {
            StepScope(ref _scopes[scope], seconds, playables);
        }

        _warps.AddRange(TimelineWarps);

        RootMotion = FinishRootMotion();

        foreach (int node in _graph.ValueOrder)
        {
            NodeContext context = new NodeContext(this, node, -1);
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
                NodeContext context = new NodeContext(this, node, -1);
                _graph.PoseNodes[node]!.Update(context);
            }
        }
    }

    /// <summary>Works out the pose from the nodes the last update read, inputs first, and gives it.</summary>
    public PoseBuffer Evaluate()
    {
        DeltaTime = _sinceEvaluated;
        _sinceEvaluated = 0;
        foreach (GraphStep step in _graph.Steps)
        {
            if (_active[step.Node])
            {
                NodeContext context = new NodeContext(this, step.Node, step.Part);
                _graph.PoseNodes[step.Node]!.Evaluate(context);
            }
        }

        return Pose;
    }

    /// <summary>Whether the node of that id ran in the last update, for tools that show the graph live.</summary>
    public bool HasRun(string id)
    {
        int node;
        if (!_graph.Ids.TryGetValue(id, out node))
        {
            return false;
        }

        return _active[node];
    }

    /// <summary>The value the value node of that id gave in the last update; 0 for a pose node.</summary>
    public float GetNodeValue(string id)
    {
        int node;
        if (!_graph.Ids.TryGetValue(id, out node))
        {
            return 0;
        }

        return _values[node];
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
            throw new ArgumentException("The pose graph stores no pose named " + name + ".", nameof(name));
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
            Memory = (float[])_memory.Clone(),
            Values = (float[])_values.Clone(),
            Active = (bool[])_active.Clone(),
            Reads = (ulong[])_reads.Clone(),
            Parameters = (float[])_parameters.Clone(),
            Extra = new Dictionary<string, float>(_extra, StringComparer.Ordinal),
            Scopes = (ScopeState[])_scopes.Clone(),
            Tags = _tags.ToArray(),
            StoredPoses = stored,
            HeldPoses = CopyHeldPoses(),
            Lod = _lod,
            FrameLod = _frameLod,
            DeltaTime = DeltaTime,
        };
    }

    private float[]?[] CopyHeldPoses()
    {
        float[]?[] copies = new float[]?[_held.Length];
        for (int scope = 0; scope < _held.Length; scope++)
        {
            PoseBuffer? held = _held[scope];
            if (held is not null)
            {
                copies[scope] = held.Data.ToArray();
            }
        }

        return copies;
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
        foreach (KeyValuePair<string, float> pair in snapshot.Extra)
        {
            string name = pair.Key;
            float value = pair.Value;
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
            float[]? held = snapshot.HeldPoses[scope];
            if (held is null)
            {
                continue;
            }

            PoseBuffer? pose = _held[scope];
            if (pose is null)
            {
                pose = _graph.Body.CreatePose();
                _held[scope] = pose;
            }

            held.CopyTo(pose.Data);
        }

        _lod = snapshot.Lod;
        _changed = true;
        _frameLod = snapshot.FrameLod;
        DeltaTime = snapshot.DeltaTime;
    }

    /// <summary>The scope's play, as a scope node reports it.</summary>
    internal ref readonly ScopeState GetScope(int index)
    {
        return ref _scopes[index];
    }

    /// <summary>The value the node of that id gave in the last update.</summary>
    internal float GetValue(string id)
    {
        return _values[_graph.Ids[id]];
    }

    internal PoseBuffer GetOutput(int node)
    {
        return _buffers[_graph.Buffers[node]];
    }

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

    internal Span<float> GetMemory(int node)
    {
        return _memory.AsSpan(_graph.MemoryOffsets[node], _graph.Nodes[node].MemorySize);
    }

    internal float GetParameter(int slot)
    {
        return _parameters[slot];
    }

    internal PoseBuffer GetStoredPose(int slot)
    {
        return _storedPoses[slot];
    }

    internal bool IsRead(int node, int pin)
    {
        return (_reads[node] & (1UL << pin)) != 0;
    }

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
        PlayableContext context = new PlayableContext(this);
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
        PoseBuffer? held = _held[index];
        if (held is null)
        {
            held = _graph.Body.CreatePose();
            _held[index] = held;
        }

        if (_holding is null)
        {
            _holding = _graph.Body.CreatePose();
        }

        SampleScope(index, _holding, default);
        held.CopyFrom(_holding);
    }

    /// <summary>Steps what plays in the scope and, while a cross-fade lasts, what played before, each moving the actor by its share.</summary>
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

    /// <summary>Replaces how this update moves the actor, as a warp does from its node's update.</summary>
    internal void SetRootMotion(in JointTransform motion)
    {
        RootMotion = motion;
    }

    /// <summary>The node's own object for this actor, made the first time it is asked for and dropped when a snapshot is restored.</summary>
    internal T GetState<T>(int node)
        where T : class, new()
    {
        T? state = _states[node] as T;
        if (state is null)
        {
            state = new T();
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

        // Shares past one (scopes moving the actor at once) are averaged, the turn and the move alike.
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

        throw new ArgumentException("The pose graph has no scope named " + name + ".", nameof(name));
    }
}
