using System;
using System.Collections.Generic;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation.Animators;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Timelines;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Animation.Logic;

/// <summary>
/// One actor's logic over its setup, stepped each frame on a worker, or on the main thread while its motions may play timelines: fills the bound parameters from the world, then steps
/// each machine, taking the first transition whose conditions have held long enough (unless its state queues them until what it
/// plays is done, a transition between motions with it), and plays into the machine's scope what its state asks, the motion
/// maps' entry for the actor's tags, a transition between motions first when the maps have one, changing entry when a change
/// of tags picks another. An entry may play a timeline of the setup instead, its state done once the timeline ends and the timeline
/// cut when the state or the entry changes.
/// </summary>
public sealed class ActorLogic : IAnimationView
{
    private readonly PoseGraphInstance _instance;
    private readonly ActorSetup _setup;
    private readonly LogicSources _sources;
    private readonly Entity _entity;
    private readonly MachineRun[] _runs;
    private readonly string[] _boundNames;
    private readonly ParameterBinding[] _bindings;
    private readonly AnimationBindingSource?[] _reads;
    private readonly bool[] _resolved;
    private readonly float[] _smoothed;
    private readonly HashSet<string> _held = new HashSet<string>(StringComparer.Ordinal);
    private readonly bool[] _started;
    private readonly RuleContext _rules;
    private readonly Func<Tag, bool> _holds;
    private MotionStack _motions = MotionStack.Empty;
    private MachineRun? _checking;

    internal ActorLogic(PoseGraphInstance instance, ActorSetup setup, LogicSources sources, Entity entity)
    {
        _instance = instance;
        _setup = setup;
        _sources = sources;
        _entity = entity;
        PoseGraph graph = instance.Graph;
        _runs = new MachineRun[graph.Machines.Count];
        for (int index = 0; index < _runs.Length; index++)
        {
            _runs[index] = new MachineRun(graph.Machines[index]);
        }

        List<string> names = new List<string>();
        List<ParameterBinding> bindings = new List<ParameterBinding>();
        foreach (KeyValuePair<string, SetupParameter> pair in graph.SetupParameters)
        {
            string name = pair.Key;
            SetupParameter parameter = pair.Value;
            instance.SetParameter(name, parameter.Default);
            if (parameter.Binding is not null)
            {
                names.Add(name);
                bindings.Add(parameter.Binding);
            }
        }

        _boundNames = names.ToArray();
        _bindings = bindings.ToArray();
        _reads = new AnimationBindingSource?[_bindings.Length];
        _resolved = new bool[_bindings.Length];
        _smoothed = new float[_bindings.Length];
        _started = new bool[_bindings.Length];
        _rules = new RuleContext(entity, entity, sources.Facts, sources.Tags, sources.Entities);
        _holds = HasTag;
    }

    /// <summary>Whether a clip, take or blend space a state played scales a joint.</summary>
    public bool ScalesJoints { get; private set; }

    bool IAnimationView.IsStateDone
    {
        get
        {
            return IsCheckedDone;
        }
    }

    float IAnimationView.StateTime
    {
        get
        {
            if (_checking is null)
            {
                return 0;
            }

            return _checking.Time;
        }
    }

    RuleContext IAnimationView.Rules
    {
        get
        {
            return _rules;
        }
    }

    public MotionStack Motions => _motions;

    /// <summary>Whether a step may start or cut a timeline, which other actors may share, so it is taken on the main thread.</summary>
    internal bool UsesTimelines
    {
        get
        {
            for (int index = 0; index < _runs.Length; index++)
            {
                if (_runs[index].Timeline.Length > 0)
                {
                    return true;
                }
            }

            return _motions.HasTimelines;
        }
    }

    /// <summary>Whether what the state being checked plays is done, its transition between motions too.</summary>
    private bool IsCheckedDone
    {
        get
        {
            MachineRun? run = _checking;
            return run is not null && !run.InTransition && IsDone(run);
        }
    }

    public float GetParameter(string name)
    {
        return _instance.GetParameter(name);
    }

    public bool HasTag(Tag tag)
    {
        return _instance.HasTag(tag);
    }

    /// <summary>Whether one of the machines plays into the scope, so the animator's plays leave it alone.</summary>
    public bool IsMachineScope(string scope)
    {
        foreach (MachineRun run in _runs)
        {
            if (string.Equals(run.Machine.Scope, scope, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The state the machine is in, or empty before its first step or for a machine the setup doesn't have.</summary>
    public string GetState(string machine)
    {
        MachineRun? run = FindRun(machine);
        if (run is null || run.State < 0)
        {
            return "";
        }

        return run.Machine.States[run.State];
    }

    /// <summary>What the machine plays: its entry's name, or the path of a transition or a file its state plays straight.</summary>
    public string GetPlaying(string machine)
    {
        return FindRun(machine)?.Playing ?? "";
    }

    /// <summary>The scope the machine plays into, or empty for a machine the setup has not.</summary>
    public string GetScope(string machine)
    {
        return FindRun(machine)?.Machine.Scope ?? "";
    }

    internal void SetMotions(MotionStack motions)
    {
        _motions = motions;
    }

    /// <summary>Lets a timeline play into the machine's scope: the machine runs on but plays nothing there until it is released.</summary>
    internal void Hold(string scope)
    {
        _held.Add(scope);
    }

    /// <summary>Gives the scope back to its machine, which plays what its state plays again over <paramref name="fade"/> seconds.</summary>
    internal void Release(string scope, float fade)
    {
        if (!_held.Remove(scope))
        {
            return;
        }

        string path = GetPlayingPath(scope);
        Play(scope, path, fade, FadeCurve.Ease);
    }

    /// <summary>The file the machine playing into the scope plays: its entry's, a transition's or the state's own; empty for none.</summary>
    internal string GetPlayingPath(string scope)
    {
        foreach (MachineRun run in _runs)
        {
            if (string.Equals(run.Machine.Scope, scope, StringComparison.Ordinal))
            {
                return run.Entry?.Plays ?? run.Playing;
            }
        }

        return "";
    }

    /// <summary>Fills the bound parameters, reading the world's sources and the motion the actor measured, over <paramref name="seconds"/>.</summary>
    internal void Bind(in MeasuredMotion motion, float seconds)
    {
        for (int index = 0; index < _bindings.Length; index++)
        {
            ParameterBinding binding = _bindings[index];
            if (!_resolved[index])
            {
                _resolved[index] = true;
                AnimationBindingSource source;
                if (_sources.Bindings.TryGet(binding.From, out source))
                {
                    _reads[index] = source;
                }
            }

            float value = Read(index, binding.From, in motion);
            if (binding.Remap is not null)
            {
                value = binding.Remap.Apply(value);
            }

            value = KeyedCurve.Evaluate(binding.Curve, value);
            if (binding.Smoothing > 0 && _started[index])
            {
                float share = 1 - MathF.Exp(-MathF.Max(seconds, 0) / binding.Smoothing);
                value = _smoothed[index] + ((value - _smoothed[index]) * share);
            }

            _smoothed[index] = value;
            _started[index] = true;
            _instance.SetParameter(_boundNames[index], value);
        }
    }

    /// <summary>Steps every machine by <paramref name="seconds"/>, the first step entering each one's entry state at once.</summary>
    internal void Step(float seconds)
    {
        foreach (MachineRun run in _runs)
        {
            StepMachine(run, seconds);
        }

        _checking = null;
    }

    public LogicSnapshot Snapshot()
    {
        Dictionary<string, MachineSnapshot> machines = new Dictionary<string, MachineSnapshot>(StringComparer.Ordinal);
        foreach (MachineRun run in _runs)
        {
            machines[run.Machine.Name] = run.Snapshot();
        }

        Dictionary<string, float> bound = new Dictionary<string, float>(StringComparer.Ordinal);
        for (int index = 0; index < _boundNames.Length; index++)
        {
            bound[_boundNames[index]] = _smoothed[index];
        }

        return new LogicSnapshot(machines, bound);
    }

    /// <summary>Puts the machines and the smoothed parameters back as the snapshot holds them; the scopes' plays come back with the graph's own snapshot.</summary>
    public void Restore(LogicSnapshot snapshot)
    {
        foreach (MachineRun run in _runs)
        {
            MachineSnapshot? saved;
            if (!snapshot.Machines.TryGetValue(run.Machine.Name, out saved))
            {
                continue;
            }

            run.State = run.Machine.FindState(saved.State);
            run.Time = saved.Time;
            Array.Clear(run.Held);
            int held = Math.Min(run.Held.Length, saved.Held.Length);
            Array.Copy(saved.Held, run.Held, held);
            run.Playing = saved.Playing;
            run.InTransition = saved.InTransition;
            run.Entry = FindEntry(run, saved.Entry);
            WaitAgain(run);
        }

        for (int index = 0; index < _boundNames.Length; index++)
        {
            float value;
            _started[index] = snapshot.Bound.TryGetValue(_boundNames[index], out value);
            _smoothed[index] = value;
        }
    }

    private float Read(int index, string from, in MeasuredMotion motion)
    {
        AnimationBindingSource? source = _reads[index];
        if (source is not null)
        {
            return source(_entity);
        }

        switch (from)
        {
            case AnimationBindings.MotionSpeed:
                return motion.Speed;
            case AnimationBindings.MotionDirection:
                return motion.Direction;
            case AnimationBindings.MotionTurnRate:
                return motion.TurnRate;
            default:
                return 0;
        }
    }

    private void StepMachine(MachineRun run, float seconds)
    {
        StateMachine machine = run.Machine;
        if (run.State < 0)
        {
            Enter(run, machine.Entry, null);
            return;
        }

        run.Time += seconds;
        if (run.InTransition && _instance.IsDone(machine.Scope))
        {
            SetupState state = machine.GetState(run.State);
            run.InTransition = false;
            PlayEntry(run, state.BlendIn, FadeCurve.Ease);
        }
        else if (!run.InTransition)
        {
            Repick(run);
        }

        int taken = Check(run, seconds);
        if (taken >= 0)
        {
            SetupTransition transition = machine.GetTransition(taken);
            int target = machine.GetTarget(taken);
            Enter(run, target, transition);
        }
    }

    /// <summary>Counts how long each transition out has held and gives the first that may be taken, or -1.</summary>
    private int Check(MachineRun run, float seconds)
    {
        StateMachine machine = run.Machine;
        _checking = run;
        SetupState state = machine.GetState(run.State);
        bool busy = state.WhenBusy == WhenBusy.Queue && !IsCheckedDone;
        ReadOnlySpan<int> outgoing = machine.GetOutgoing(run.State);
        int taken = -1;
        for (int index = 0; index < outgoing.Length; index++)
        {
            SetupTransition transition = machine.GetTransition(outgoing[index]);
            bool holds = Holds(transition.Conditions);
            run.Held[index] = holds ? run.Held[index] + seconds : 0;
            if (taken < 0 && holds && !busy && run.Held[index] >= transition.HeldFor)
            {
                taken = outgoing[index];
            }
        }

        return taken;
    }

    private bool Holds(List<AnimationCondition> conditions)
    {
        for (int index = 0; index < conditions.Count; index++)
        {
            AnimationCondition condition = conditions[index];
            if (condition.Evaluate(this) == condition.Invert)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Enters the state, through the transition (none for the first), playing a transition between motions first when the maps have one.</summary>
    private void Enter(MachineRun run, int target, SetupTransition? transition)
    {
        StateMachine machine = run.Machine;
        string scope = machine.Scope;
        string fromMotion = "";
        if (run.State >= 0)
        {
            fromMotion = machine.GetMotion(run.State);
        }

        EndTimeline(run);
        float phase = _instance.GetPhase(scope);
        float blend = transition?.Blend ?? 0;
        FadeCurve curve = transition?.Curve ?? FadeCurve.Ease;
        run.State = target;
        run.Time = 0;
        run.InTransition = false;
        Array.Clear(run.Held);
        SetupState state = machine.GetState(target);
        if (state.Plays.Length > 0)
        {
            run.Entry = null;
            run.Playing = state.Plays;
            Play(scope, state.Plays, blend, curve);
        }
        else
        {
            string motion = machine.GetMotion(target);
            MotionTransition? between = null;
            if (fromMotion.Length > 0)
            {
                between = _motions.FindTransition(fromMotion, motion, _holds);
            }

            if (between is not null)
            {
                run.Entry = null;
                run.Playing = between.Plays;
                run.InTransition = true;
                Play(scope, between.Plays, blend, curve);
                return;
            }

            PlayEntry(run, blend, curve);
        }

        if (transition?.Sync == TransitionSync.Phase)
        {
            _instance.SetPhase(scope, phase);
        }
    }

    /// <summary>Plays a different entry of the state's motion when the actor's tags now pick one.</summary>
    private void Repick(MachineRun run)
    {
        SetupState state = run.Machine.GetState(run.State);
        if (state.Plays.Length > 0)
        {
            return;
        }

        string motion = run.Machine.GetMotion(run.State);
        MotionEntry? entry = _motions.FindEntry(motion, _holds);
        if (ReferenceEquals(entry, run.Entry))
        {
            return;
        }

        float blend = entry?.BlendIn ?? state.BlendIn;
        PlayEntry(run, blend, FadeCurve.Ease);
    }

    private void PlayEntry(MachineRun run, float blend, FadeCurve curve)
    {
        string motion = run.Machine.GetMotion(run.State);
        MotionEntry? entry = _motions.FindEntry(motion, _holds);
        EndTimeline(run);
        run.Entry = entry;
        if (entry is null)
        {
            run.Playing = "";
            if (!_held.Contains(run.Machine.Scope))
            {
                _instance.Stop(run.Machine.Scope, blend);
            }

            return;
        }

        run.Playing = entry.Name;
        if (entry.Timeline.Length > 0)
        {
            StartTimeline(run, entry.Timeline);
            return;
        }

        Play(run.Machine.Scope, entry.Plays, blend, curve);
    }

    private bool IsDone(MachineRun run)
    {
        if (run.Timeline.Length > 0)
        {
            return HasTimelineEnded(run);
        }

        return _instance.IsDone(run.Machine.Scope);
    }

    /// <summary>Asks for the entry's timeline on the actor, which plays into its scopes from the next frame; what played goes on until then.</summary>
    private void StartTimeline(MachineRun run, string timeline)
    {
        run.Timeline = timeline;
        TimelinePlayer? timelines = _sources.Timelines;
        if (timelines is not null)
        {
            timelines.Play(_entity, timeline, Entity.None);
        }
    }

    /// <summary>Whether the timeline the run's entry plays is no longer asked for or playing: ended, cut, refused or never there.</summary>
    private bool HasTimelineEnded(MachineRun run)
    {
        TimelinePlayer? timelines = _sources.Timelines;
        if (timelines is null)
        {
            return true;
        }

        TimelineStatusType status = timelines.GetStatus(_entity, run.Timeline);
        return status != TimelineStatusType.Waiting && status != TimelineStatusType.Playing;
    }

    /// <summary>Cuts short the timeline the run's entry plays, or takes it back when it has not started yet.</summary>
    private void EndTimeline(MachineRun run)
    {
        string timeline = run.Timeline;
        run.Timeline = "";
        TimelinePlayer? timelines = _sources.Timelines;
        if (timeline.Length == 0 || timelines is null)
        {
            return;
        }

        TimelinePlay? play = timelines.Find(_entity);
        if (play is not null && play.Timeline.Name == timeline)
        {
            timelines.Cut(_entity);
            return;
        }

        timelines.Withdraw(_entity, timeline);
    }

    /// <summary>Waits again for the timeline a restored entry plays, which the save brings back with the actor.</summary>
    private void WaitAgain(MachineRun run)
    {
        run.Timeline = "";
        MotionEntry? entry = run.Entry;
        if (_sources.Timelines is null || run.InTransition || entry is null || entry.Timeline.Length == 0)
        {
            return;
        }

        run.Timeline = entry.Timeline;
    }

    private void Play(string scope, string path, float blend, FadeCurve curve)
    {
        if (_held.Contains(scope))
        {
            return;
        }

        BoundPlayable? playable = _setup.FindPlayable(path);
        if (playable is null)
        {
            _instance.Stop(scope, blend);
            return;
        }

        ScalesJoints |= playable.ScalesJoints;
        _instance.Play(scope, playable.Playable, blend, curve);
    }

    private MotionEntry? FindEntry(MachineRun run, string name)
    {
        if (run.State < 0 || name.Length == 0)
        {
            return null;
        }

        string motion = run.Machine.GetMotion(run.State);
        foreach (MotionMapFile map in _motions.Maps)
        {
            List<MotionEntry>? entries;
            if (!map.Motions.TryGetValue(motion, out entries))
            {
                continue;
            }

            foreach (MotionEntry entry in entries)
            {
                if (entry.Name == name)
                {
                    return entry;
                }
            }
        }

        return null;
    }

    private MachineRun? FindRun(string machine)
    {
        foreach (MachineRun run in _runs)
        {
            if (string.Equals(run.Machine.Name, machine, StringComparison.Ordinal))
            {
                return run;
            }
        }

        return null;
    }
}
