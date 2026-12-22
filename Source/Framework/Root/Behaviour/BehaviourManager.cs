using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;

namespace Straylight.Framework.Behaviour;

/// <summary>
/// Runs state trees for agents: an agent is a row (its tree, its deepest live state, its next turn, its values), and each state of
/// each tree keeps the agents in it packed, so a task is called once a frame with all of them. Agents decide on news: a state's
/// tasks ended, a signal came, or their turn came (every <see cref="StateTree.TurnSeconds"/>, at most
/// <see cref="DecisionsPerFrame"/> turns a frame). The root declares the tasks <c>wait</c>, <c>applyEffects</c> and
/// <c>setValue</c>; Navigation, Animation and kits declare theirs.
/// </summary>
public sealed class BehaviourManager
{
    public const string Extension = ".slstates";

    /// <summary>Turns a frame when nobody says otherwise.</summary>
    public const int DefaultDecisionsPerFrame = 256;

    private const int NoState = -1;
    private const int Ending = -2;
    private const int NoTransition = int.MinValue;
    private const int Depth = StateTree.MaxDepth;

    public readonly BehaviourTaskTypes Tasks = new BehaviourTaskTypes();

    private readonly TagRegistry _tags;
    private readonly RuleTypes _rules;
    private readonly FactDatabase _facts;
    private readonly TagTable _entityTags;
    private readonly EntityManager _entities;
    private readonly EntityNames _names;
    private readonly ResourceManager _resources;
    private readonly LogCategory _log;
    private readonly List<TreeAgents> _trees = new List<TreeAgents>();
    private readonly EntityMap _agents = new EntityMap(64);
    private int[] _treeOf = new int[64];
    private int[] _deepest = new int[64];
    private bool[] _started = new bool[64];
    private double[] _nextTurn = new double[64];
    private int[] _stateRows = new int[64 * Depth];
    private BehaviourValue[] _values = Array.Empty<BehaviourValue>();
    private int _valueStride;
    private BehaviourNews[] _news = new BehaviourNews[64];
    private int _newsCount;
    private BehaviourNews[] _reading = new BehaviourNews[64];
    private Entity[] _ending = new Entity[16];
    private int _endingCount;
    private Entity[] _removing = new Entity[16];
    private int _removingCount;
    private StateAgents[] _dirty = new StateAgents[16];
    private int _dirtyCount;
    private Entity[] _scratch = new Entity[64];
    private readonly int[] _path = new int[Depth];
    private BehaviourEvent[] _pending = new BehaviourEvent[64];
    private int _pendingCount;
    private BehaviourEvent[] _events = new BehaviourEvent[64];
    private int _eventCount;
    private BehaviourStatistics _statistics;
    private int _decisionsPerFrame = DefaultDecisionsPerFrame;
    private int _cursor;
    private double _now;
    private float _seconds;
    private bool _updating;

    public BehaviourManager(
        TagRegistry tags,
        RuleTypes rules,
        FactDatabase facts,
        TagTable entityTags,
        EntityManager entities,
        EntityNames names,
        ResourceManager resources,
        LogCategory log)
    {
        _tags = tags;
        _rules = rules;
        _facts = facts;
        _entityTags = entityTags;
        _entities = entities;
        _names = names;
        _resources = resources;
        _log = log;
        Tasks.Register("wait", WaitTask.Read);
        Tasks.Register("applyEffects", ReadApplyEffects);
        Tasks.Register("setValue", ReadSetValue);
        StateTreeLoader loader = new StateTreeLoader(Tasks, rules, tags);
        resources.Register(ResourceType.Binary<StateTree>("stateTree", loader, new string[] { Extension }));
    }

    /// <summary>Turns taken in one frame at most; the agents whose turn came after wait for the next frame, in order.</summary>
    public int DecisionsPerFrame
    {
        get
        {
            return _decisionsPerFrame;
        }

        set
        {
            if (value < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "A frame takes one turn at least.");
            }

            _decisionsPerFrame = value;
        }
    }

    /// <summary>The states entered and left and the trees ended in the last update, and since the one before.</summary>
    public ReadOnlySpan<BehaviourEvent> Events
    {
        get
        {
            return new ReadOnlySpan<BehaviourEvent>(_events, 0, _eventCount);
        }
    }

    public BehaviourStatistics Statistics
    {
        get
        {
            return _statistics;
        }
    }

    /// <summary>The tree of a path, read once and kept; a missing or broken file throws <see cref="ResourceException"/>.</summary>
    public StateTree LoadTree(string path)
    {
        StateTree tree = _resources.Load<StateTree>(path);
        Adopt(tree);
        return tree;
    }

    /// <summary>The agent runs the tree: it enters the first state whose conditions hold at the next update.</summary>
    public void Add(Entity agent, StateTree tree)
    {
        TreeAgents run = Adopt(tree);
        AddRow(agent, run);
        AddNews(new BehaviourNews(agent, BehaviourNewsType.Start, Tag.None, NoState, TaskStatusType.Running));
    }

    /// <summary>The agent stops running its tree: its states' tasks are told it left. During an update, at the update's end.</summary>
    public bool Remove(Entity agent)
    {
        int row = _agents.GetRow(agent);
        if (row < 0)
        {
            return false;
        }

        if (_updating)
        {
            Append(ref _removing, ref _removingCount, agent);
            return true;
        }

        RemoveAgent(row, agent);
        return true;
    }

    public bool Has(Entity agent)
    {
        return _agents.GetRow(agent) >= 0;
    }

    /// <summary>The agent's deepest live state; none before it entered one, or when it runs no tree.</summary>
    public Tag GetState(Entity agent)
    {
        int row = _agents.GetRow(agent);
        if (row < 0)
        {
            return Tag.None;
        }

        int deepest = _deepest[row];
        if (deepest < 0)
        {
            return Tag.None;
        }

        return _trees[_treeOf[row]].Tree.States[deepest];
    }

    /// <summary>True when the agent's deepest state is the state or under it.</summary>
    public bool IsIn(Entity agent, Tag state)
    {
        int row = _agents.GetRow(agent);
        if (row < 0)
        {
            return false;
        }

        int deepest = _deepest[row];
        StateTree tree = _trees[_treeOf[row]].Tree;
        int index = tree.Find(state);
        if (deepest < 0 || index < 0)
        {
            return false;
        }

        return tree.IsUnder(deepest, index);
    }

    /// <summary>Tells the agent something happened; it decides at the next update. A signal no transition of its tree hears is dropped.</summary>
    public void Signal(Entity agent, Tag signal)
    {
        int row = _agents.GetRow(agent);
        if (row < 0)
        {
            return;
        }

        StateTree tree = _trees[_treeOf[row]].Tree;
        if (!Hears(tree, signal))
        {
            return;
        }

        AddNews(new BehaviourNews(agent, BehaviourNewsType.Signal, signal, NoState, TaskStatusType.Running));
    }

    public void Signal(ReadOnlySpan<Entity> agents, Tag signal)
    {
        for (int i = 0; i < agents.Length; i++)
        {
            Signal(agents[i], signal);
        }
    }

    /// <summary>Sets one of the agent's values; a key its tree does not declare throws.</summary>
    public bool SetValue(Entity agent, Tag key, BehaviourValue value)
    {
        int row = _agents.GetRow(agent);
        if (row < 0)
        {
            return false;
        }

        int place = FindKey(row, key);
        _values[row * _valueStride + place] = value;
        return true;
    }

    /// <summary>One of the agent's values; none when the entity runs no tree. A key its tree does not declare throws.</summary>
    public BehaviourValue GetValue(Entity agent, Tag key)
    {
        int row = _agents.GetRow(agent);
        if (row < 0)
        {
            return BehaviourValue.None;
        }

        int place = FindKey(row, key);
        return _values[row * _valueStride + place];
    }

    /// <summary>The entity under the tree's target key, whom its conditions are about; none when it has none.</summary>
    public Entity GetTarget(Entity agent)
    {
        int row = _agents.GetRow(agent);
        if (row < 0)
        {
            return Entity.None;
        }

        return GetTargetOfRow(row);
    }

    /// <summary>
    /// Once a frame: time goes on in every state, agents decide on their news and then their turns, tasks hear who entered and left,
    /// every task is called with its agents, and states whose tasks all ended are news for the next update.
    /// </summary>
    public void Update(float seconds)
    {
        _updating = true;
        _now += seconds;
        _seconds = seconds;
        _statistics = default;
        AdvanceTime(seconds);
        ReadNews();
        TakeTurns();
        RemoveEnding();
        FlushTasks();
        UpdateTasks(seconds);
        FindCompleted();
        _updating = false;
        RemoveWaiting();
        _statistics.Agents = _agents.Count;
        Publish();
    }

    /// <summary>At the frame's end: the destroyed leave the table, and their states' tasks are told at once.</summary>
    public void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        bool removed = false;
        for (int i = 0; i < destroyed.Length; i++)
        {
            int row = _agents.GetRow(destroyed[i]);
            if (row >= 0)
            {
                RemoveAgent(row, destroyed[i]);
                removed = true;
            }
        }

        if (removed)
        {
            FlushTasks();
        }
    }

    internal void SaveState(SaveWriter writer)
    {
        int count = 0;
        for (int row = 0; row < _agents.Count; row++)
        {
            if (IsSaved(row))
            {
                count++;
            }
        }

        writer.Write(count);
        for (int row = 0; row < _agents.Count; row++)
        {
            if (IsSaved(row))
            {
                SaveAgent(writer, row);
            }
        }
    }

    internal void LoadState(ref SaveReader reader)
    {
        ResetState();
        int count = reader.ReadInt();
        BehaviourValue[] values = new BehaviourValue[8];
        Tag[] keys = new Tag[8];
        for (int i = 0; i < count; i++)
        {
            EntityId id = reader.ReadId();
            string path = reader.ReadText();
            bool started = reader.ReadBool();
            float turnIn = reader.ReadNumber();
            int valueCount = reader.ReadInt();
            if (values.Length < valueCount)
            {
                values = new BehaviourValue[valueCount];
                keys = new Tag[valueCount];
            }

            for (int place = 0; place < valueCount; place++)
            {
                keys[place] = reader.ReadTag();
                values[place] = ReadValue(ref reader);
            }

            Entity agent = _names.Find(id);
            StateTree? tree = null;
            string? problem = null;
            bool found = !agent.IsNone && _resources.TryLoad(path, out tree, out problem);
            if (!agent.IsNone && !found)
            {
                _log.Write(LogLevel.Warning, "A saved agent's state tree was not run again: " + problem);
            }

            int row = -1;
            if (found)
            {
                TreeAgents run = Adopt(tree!);
                row = AddRow(agent, run);
                _started[row] = started;
                SetSavedValues(row, run.Tree, keys.AsSpan(0, valueCount), values.AsSpan(0, valueCount));
                if (turnIn >= 0)
                {
                    _nextTurn[row] = _now + turnIn;
                }

                if (!started)
                {
                    AddNews(new BehaviourNews(agent, BehaviourNewsType.Start, Tag.None, NoState, TaskStatusType.Running));
                }
            }

            LoadStates(ref reader, row, agent);
        }
    }

    internal void ResetState()
    {
        for (int row = _agents.Count - 1; row >= 0; row--)
        {
            Entity agent = _agents.GetEntity(row);
            RemoveAgent(row, agent);
        }

        _newsCount = 0;
        _endingCount = 0;
        _removingCount = 0;
        _cursor = 0;
    }

    private TreeAgents Adopt(StateTree tree)
    {
        int slot = tree.Slot;
        if (slot >= 0 && slot < _trees.Count && ReferenceEquals(_trees[slot].Tree, tree))
        {
            return _trees[slot];
        }

        slot = _trees.Count;
        tree.Slot = slot;
        TreeAgents run = new TreeAgents(tree, slot);
        _trees.Add(run);
        if (tree.Keys.Length > _valueStride)
        {
            Restride(tree.Keys.Length);
        }

        return run;
    }

    private int AddRow(Entity agent, TreeAgents run)
    {
        int row = _agents.Add(agent);
        if (_treeOf.Length < _agents.Capacity)
        {
            GrowRows(_agents.Capacity);
        }

        _treeOf[row] = run.Tree.Slot;
        _deepest[row] = NoState;
        _started[row] = false;
        _nextTurn[row] = double.PositiveInfinity;
        Array.Fill(_values, BehaviourValue.None, row * _valueStride, _valueStride);
        return row;
    }

    private void RemoveAgent(int row, Entity agent)
    {
        TreeAgents run = _trees[_treeOf[row]];
        if (_deepest[row] >= 0)
        {
            ExitTo(row, agent, run, NoState);
        }

        RemoveRow(agent);
    }

    // The table's last row moves into the gap, with its states' rows and its values.
    private void RemoveRow(Entity agent)
    {
        int row;
        int moved;
        if (!_agents.Remove(agent, out row, out moved) || moved == row)
        {
            return;
        }

        _treeOf[row] = _treeOf[moved];
        _deepest[row] = _deepest[moved];
        _started[row] = _started[moved];
        _nextTurn[row] = _nextTurn[moved];
        Array.Copy(_stateRows, moved * Depth, _stateRows, row * Depth, Depth);
        Array.Copy(_values, moved * _valueStride, _values, row * _valueStride, _valueStride);
    }

    private void AdvanceTime(float seconds)
    {
        for (int tree = 0; tree < _trees.Count; tree++)
        {
            StateAgents[] states = _trees[tree].States;
            for (int state = 0; state < states.Length; state++)
            {
                StateAgents agents = states[state];
                Span<float> time = new Span<float>(agents.Time, 0, agents.Count);
                for (int i = 0; i < time.Length; i++)
                {
                    time[i] += seconds;
                }
            }
        }
    }

    // News that arrives while the news is read waits for the next update.
    private void ReadNews()
    {
        int count = _newsCount;
        BehaviourNews[] reading = _news;
        _news = _reading;
        _reading = reading;
        _newsCount = 0;
        for (int i = 0; i < count; i++)
        {
            BehaviourNews news = reading[i];
            int row = _agents.GetRow(news.Agent);
            if (row < 0 || _deepest[row] == Ending)
            {
                continue;
            }

            TreeAgents run = _trees[_treeOf[row]];
            switch (news.Type)
            {
                case BehaviourNewsType.Start:
                    StartTree(row, news.Agent, run);
                    break;
                case BehaviourNewsType.Signal:
                    ReadSignal(row, news.Agent, run, news.Signal);
                    break;
                default:
                    ReadCompleted(row, news.Agent, run, news.State, news.Result);
                    break;
            }
        }
    }

    private void StartTree(int row, Entity agent, TreeAgents run)
    {
        if (_started[row])
        {
            return;
        }

        _started[row] = true;
        SelectFrom(row, agent, run, NoState);
        ScheduleTurn(row, run.Tree);
    }

    private void ReadSignal(int row, Entity agent, TreeAgents run, Tag signal)
    {
        _statistics.Signals++;
        int deepest = _deepest[row];
        if (deepest < 0)
        {
            return;
        }

        int target = FindTransition(row, agent, run.Tree, deepest, TransitionTriggerType.Signal, signal);
        if (target != NoTransition)
        {
            Take(row, agent, run, target);
        }
    }

    // A state's end is decided by the state's own transitions, then its parents'; when none takes it, the tree starts again.
    private void ReadCompleted(int row, Entity agent, TreeAgents run, int state, TaskStatusType result)
    {
        StateTree tree = run.Tree;
        int deepest = _deepest[row];
        if (deepest < 0 || !tree.IsUnder(deepest, state))
        {
            return;
        }

        int stateRow = _stateRows[row * Depth + tree.Depths[state]];
        if (!run.States[state].Reported[stateRow])
        {
            return;
        }

        TransitionTriggerType trigger = TransitionTriggerType.Succeeded;
        if (result == TaskStatusType.Failed)
        {
            trigger = TransitionTriggerType.Failed;
        }

        int target = FindTransition(row, agent, tree, state, trigger, Tag.None);
        if (target == NoTransition)
        {
            target = StateTransition.ToTop;
            if (!run.LoopTold && run.States[state].Time[stateRow] <= _seconds)
            {
                run.LoopTold = true;
                _log.Write(LogLevel.Warning, tree.Path + ": the state " + _tags.GetName(tree.States[state]) + " ends as soon as it is entered and no transition takes it on, so the tree starts again and again.");
            }
        }

        Take(row, agent, run, target);
    }

    private void TakeTurns()
    {
        int count = _agents.Count;
        if (count == 0)
        {
            return;
        }

        if (_cursor >= count)
        {
            _cursor = 0;
        }

        int cap = _decisionsPerFrame;
        int decisions = 0;
        double now = _now;
        double[] nextTurn = _nextTurn;
        for (int scanned = 0; scanned < count && decisions < cap; scanned++)
        {
            int row = _cursor;
            _cursor++;
            if (_cursor == count)
            {
                _cursor = 0;
            }

            if (nextTurn[row] > now || _deepest[row] == Ending)
            {
                continue;
            }

            decisions++;
            TakeTurn(row);
        }

        _statistics.Decisions = decisions;
    }

    private void TakeTurn(int row)
    {
        TreeAgents run = _trees[_treeOf[row]];
        StateTree tree = run.Tree;
        Entity agent = _agents.GetEntity(row);
        int deepest = _deepest[row];
        if (deepest < 0)
        {
            SelectFrom(row, agent, run, NoState);
            ScheduleTurn(row, tree);
            return;
        }

        _nextTurn[row] = _now + tree.TurnSeconds;
        int target = FindTransition(row, agent, tree, deepest, TransitionTriggerType.Turn, Tag.None);
        if (target != NoTransition)
        {
            Take(row, agent, run, target);
        }
    }

    // An agent of a tree with no turn transitions takes no turns, unless no state could be chosen for it.
    private void ScheduleTurn(int row, StateTree tree)
    {
        if (tree.HasTurns || _deepest[row] < 0)
        {
            _nextTurn[row] = _now + tree.TurnSeconds;
            return;
        }

        _nextTurn[row] = double.PositiveInfinity;
    }

    private int FindTransition(int row, Entity agent, StateTree tree, int from, TransitionTriggerType trigger, Tag signal)
    {
        RuleContext context = new RuleContext(agent, GetTargetOfRow(row), _facts, _entityTags, _entities);
        for (int state = from; state >= 0; state = tree.Parents[state])
        {
            ReadOnlySpan<StateTransition> transitions = tree.GetTransitions(state);
            for (int i = 0; i < transitions.Length; i++)
            {
                StateTransition transition = transitions[i];
                if (!Matches(transition, trigger, signal))
                {
                    continue;
                }

                if (transition.Conditions.Evaluate(in context))
                {
                    return transition.To;
                }
            }
        }

        return NoTransition;
    }

    private bool Matches(in StateTransition transition, TransitionTriggerType trigger, Tag signal)
    {
        switch (trigger)
        {
            case TransitionTriggerType.Signal:
                return transition.Trigger == TransitionTriggerType.Signal && _tags.IsA(signal, transition.Signal);
            case TransitionTriggerType.Succeeded:
            case TransitionTriggerType.Failed:
                return transition.Trigger == trigger || transition.Trigger == TransitionTriggerType.Completed;
            default:
                return transition.Trigger == trigger;
        }
    }

    private void Take(int row, Entity agent, TreeAgents run, int target)
    {
        _statistics.Transitions++;
        if (target == StateTransition.ToEnd)
        {
            ExitTo(row, agent, run, NoState);
            _deepest[row] = Ending;
            AddEvent(agent, Tag.None, BehaviourEventType.Ended);
            Append(ref _ending, ref _endingCount, agent);
            return;
        }

        if (target == StateTransition.ToTop)
        {
            ExitTo(row, agent, run, NoState);
            SelectFrom(row, agent, run, NoState);
            return;
        }

        // Going to a state leaves everything below where the two paths meet, so going to a live state enters it again.
        StateTree tree = run.Tree;
        int keep = tree.GetCommonAncestor(_deepest[row], tree.Parents[target]);
        ExitTo(row, agent, run, keep);
        int length = 0;
        for (int state = target; state != keep; state = tree.Parents[state])
        {
            _path[length] = state;
            length++;
        }

        for (int i = length - 1; i >= 0; i--)
        {
            EnterState(row, agent, run, _path[i]);
        }

        SelectFrom(row, agent, run, target);
    }

    // Enters, below the state (or at the top), the first child whose conditions hold, and so on down; stops where none holds.
    private void SelectFrom(int row, Entity agent, TreeAgents run, int parent)
    {
        StateTree tree = run.Tree;
        RuleContext context = new RuleContext(agent, GetTargetOfRow(row), _facts, _entityTags, _entities);
        int current = parent;
        while (true)
        {
            int first = 0;
            int end = tree.Count;
            if (current >= 0)
            {
                first = current + 1;
                end = tree.Ends[current];
            }

            int chosen = NoState;
            for (int child = first; child < end; child = tree.Ends[child])
            {
                if (tree.Conditions[child].Evaluate(in context))
                {
                    chosen = child;
                    break;
                }
            }

            if (chosen == NoState)
            {
                return;
            }

            EnterState(row, agent, run, chosen);
            current = chosen;
        }
    }

    private void EnterState(int row, Entity agent, TreeAgents run, int state)
    {
        StateAgents states = run.States[state];
        int stateRow = states.Add(agent);
        _stateRows[row * Depth + states.Depth] = stateRow;
        _deepest[row] = state;
        if (states.TaskCount > 0)
        {
            states.AddEntering(agent);
            MarkDirty(states);
        }

        AddEvent(agent, run.Tree.States[state], BehaviourEventType.Entered);
    }

    // Leaves the agent's states from the deepest up to the kept one, which stays live.
    private void ExitTo(int row, Entity agent, TreeAgents run, int keep)
    {
        StateTree tree = run.Tree;
        int state = _deepest[row];
        while (state >= 0 && state != keep)
        {
            LeaveState(row, agent, run, state);
            state = tree.Parents[state];
        }

        _deepest[row] = keep;
    }

    private void LeaveState(int row, Entity agent, TreeAgents run, int state)
    {
        StateAgents states = run.States[state];
        int depth = states.Depth;
        int stateRow = _stateRows[row * Depth + depth];
        bool told = states.Told[stateRow];
        Entity moved = states.RemoveAt(stateRow);
        if (!moved.IsNone)
        {
            int movedRow = _agents.GetRow(moved);
            _stateRows[movedRow * Depth + depth] = stateRow;
        }

        if (told)
        {
            states.AddLeaving(agent);
            MarkDirty(states);
        }

        AddEvent(agent, run.Tree.States[state], BehaviourEventType.Left);
    }

    private void RemoveEnding()
    {
        for (int i = 0; i < _endingCount; i++)
        {
            RemoveRow(_ending[i]);
        }

        _endingCount = 0;
    }

    private void RemoveWaiting()
    {
        for (int i = 0; i < _removingCount; i++)
        {
            int row = _agents.GetRow(_removing[i]);
            if (row >= 0)
            {
                RemoveAgent(row, _removing[i]);
            }
        }

        _removingCount = 0;
    }

    private void MarkDirty(StateAgents states)
    {
        if (states.Listed)
        {
            return;
        }

        states.Listed = true;
        if (_dirtyCount == _dirty.Length)
        {
            Array.Resize(ref _dirty, _dirtyCount * 2);
        }

        _dirty[_dirtyCount] = states;
        _dirtyCount++;
    }

    // Tasks hear who left before who entered; a task that changes who is in a state while hearing it is heard again in a second round.
    private void FlushTasks()
    {
        int first = 0;
        while (first < _dirtyCount)
        {
            int end = _dirtyCount;
            for (int i = first; i < end; i++)
            {
                TellLeaving(_dirty[i]);
            }

            for (int i = first; i < end; i++)
            {
                TellEntering(_dirty[i]);
            }

            first = end;
        }

        Array.Clear(_dirty, 0, _dirtyCount);
        _dirtyCount = 0;
    }

    private void TellLeaving(StateAgents states)
    {
        int count = states.LeavingCount;
        if (count == 0)
        {
            return;
        }

        EnsureScratch(count);
        Array.Copy(states.Leaving, _scratch, count);
        states.LeavingCount = 0;
        ReadOnlySpan<Entity> leaving = new ReadOnlySpan<Entity>(_scratch, 0, count);
        BehaviourContext context = new BehaviourContext(this, _seconds, ReadOnlySpan<float>.Empty, _facts, _entityTags, _entities);
        ReadOnlySpan<BehaviourTask> tasks = _trees[states.Tree].Tree.GetTasks(states.State);
        for (int task = 0; task < tasks.Length; task++)
        {
            tasks[task].Leave(leaving, in context);
        }
    }

    // An agent listed as entering is told only if it is still in the state and was not told yet.
    private void TellEntering(StateAgents states)
    {
        int listed = states.EnteringCount;
        EnsureScratch(listed);
        int count = 0;
        StateTree tree = _trees[states.Tree].Tree;
        for (int i = 0; i < listed; i++)
        {
            Entity agent = states.Entering[i];
            int row = _agents.GetRow(agent);
            if (row < 0 || _treeOf[row] != states.Tree)
            {
                continue;
            }

            int deepest = _deepest[row];
            if (deepest < 0 || !tree.IsUnder(deepest, states.State))
            {
                continue;
            }

            int stateRow = _stateRows[row * Depth + states.Depth];
            if (states.Told[stateRow])
            {
                continue;
            }

            states.Told[stateRow] = true;
            _scratch[count] = agent;
            count++;
        }

        states.EnteringCount = 0;
        states.Listed = false;
        if (count > 0)
        {
            ReadOnlySpan<Entity> entering = new ReadOnlySpan<Entity>(_scratch, 0, count);
            BehaviourContext context = new BehaviourContext(this, _seconds, ReadOnlySpan<float>.Empty, _facts, _entityTags, _entities);
            ReadOnlySpan<BehaviourTask> tasks = tree.GetTasks(states.State);
            for (int task = 0; task < tasks.Length; task++)
            {
                tasks[task].Enter(entering, in context);
            }
        }

        if (states.EnteringCount > 0 || states.LeavingCount > 0)
        {
            MarkDirty(states);
        }
    }

    private void UpdateTasks(float seconds)
    {
        for (int tree = 0; tree < _trees.Count; tree++)
        {
            TreeAgents run = _trees[tree];
            StateAgents[] states = run.States;
            for (int state = 0; state < states.Length; state++)
            {
                StateAgents agents = states[state];
                if (agents.Count == 0 || agents.TaskCount == 0)
                {
                    continue;
                }

                ReadOnlySpan<Entity> list = new ReadOnlySpan<Entity>(agents.Agents, 0, agents.Count);
                ReadOnlySpan<float> time = new ReadOnlySpan<float>(agents.Time, 0, agents.Count);
                BehaviourContext context = new BehaviourContext(this, seconds, time, _facts, _entityTags, _entities);
                ReadOnlySpan<BehaviourTask> tasks = run.Tree.GetTasks(state);
                for (int task = 0; task < tasks.Length; task++)
                {
                    Span<TaskStatusType> status = agents.GetStatus(task);
                    tasks[task].Update(list, status, in context);
                    _statistics.TaskCalls++;
                }
            }
        }
    }

    // Deepest states first, so a child's end is decided before its parent's when both ended in one frame.
    private void FindCompleted()
    {
        for (int tree = 0; tree < _trees.Count; tree++)
        {
            StateAgents[] states = _trees[tree].States;
            for (int state = states.Length - 1; state >= 0; state--)
            {
                StateAgents agents = states[state];
                if (agents.TaskCount > 0 && agents.Count > 0)
                {
                    FindCompleted(agents, state);
                }
            }
        }
    }

    private void FindCompleted(StateAgents agents, int state)
    {
        int capacity = agents.Capacity;
        TaskStatusType[] status = agents.Status;
        for (int row = 0; row < agents.Count; row++)
        {
            if (agents.Reported[row])
            {
                continue;
            }

            bool running = false;
            bool failed = false;
            for (int task = 0; task < agents.TaskCount; task++)
            {
                TaskStatusType value = status[task * capacity + row];
                if (value == TaskStatusType.Running)
                {
                    running = true;
                    break;
                }

                if (value == TaskStatusType.Failed)
                {
                    failed = true;
                }
            }

            if (running)
            {
                continue;
            }

            agents.Reported[row] = true;
            TaskStatusType result = TaskStatusType.Succeeded;
            if (failed)
            {
                result = TaskStatusType.Failed;
            }

            AddNews(new BehaviourNews(agents.Agents[row], BehaviourNewsType.Completed, Tag.None, state, result));
        }
    }

    private void Publish()
    {
        BehaviourEvent[] published = _events;
        _events = _pending;
        _eventCount = _pendingCount;
        _pending = published;
        _pendingCount = 0;
    }

    private void AddEvent(Entity agent, Tag state, BehaviourEventType type)
    {
        if (_pendingCount == _pending.Length)
        {
            Array.Resize(ref _pending, _pendingCount * 2);
        }

        _pending[_pendingCount] = new BehaviourEvent(agent, state, type);
        _pendingCount++;
    }

    private void AddNews(in BehaviourNews news)
    {
        if (_newsCount == _news.Length)
        {
            Array.Resize(ref _news, _newsCount * 2);
            Array.Resize(ref _reading, _news.Length);
        }

        _news[_newsCount] = news;
        _newsCount++;
    }

    private bool Hears(StateTree tree, Tag signal)
    {
        Tag[] signals = tree.Signals;
        for (int i = 0; i < signals.Length; i++)
        {
            if (_tags.IsA(signal, signals[i]))
            {
                return true;
            }
        }

        return false;
    }

    private int FindKey(int row, Tag key)
    {
        StateTree tree = _trees[_treeOf[row]].Tree;
        int place = tree.FindKey(key);
        if (place < 0)
        {
            throw new ArgumentException("'" + _tags.GetName(key) + "' is not a key of " + tree.Path + ".", nameof(key));
        }

        return place;
    }

    private Entity GetTargetOfRow(int row)
    {
        StateTree tree = _trees[_treeOf[row]].Tree;
        if (tree.TargetKey < 0)
        {
            return Entity.None;
        }

        return _values[row * _valueStride + tree.TargetKey].AsEntity;
    }

    private bool IsSaved(int row)
    {
        if (_deepest[row] == Ending)
        {
            return false;
        }

        Entity agent = _agents.GetEntity(row);
        return !_names.GetId(agent).IsNone;
    }

    private void SaveAgent(SaveWriter writer, int row)
    {
        TreeAgents run = _trees[_treeOf[row]];
        StateTree tree = run.Tree;
        Entity agent = _agents.GetEntity(row);
        writer.Write(_names.GetId(agent));
        writer.Write(tree.Path);
        writer.Write(_started[row]);
        float turnIn = -1;
        if (!double.IsPositiveInfinity(_nextTurn[row]))
        {
            turnIn = (float)Math.Max(0, _nextTurn[row] - _now);
        }

        writer.Write(turnIn);
        writer.Write(tree.Keys.Length);
        for (int place = 0; place < tree.Keys.Length; place++)
        {
            writer.Write(tree.Keys[place]);
            WriteValue(writer, _values[row * _valueStride + place]);
        }

        int deepest = _deepest[row];
        int live = 0;
        if (deepest >= 0)
        {
            live = tree.Depths[deepest] + 1;
        }

        writer.Write(live);
        for (int depth = 0; depth < live; depth++)
        {
            int state = tree.GetAncestor(deepest, depth);
            StateAgents states = run.States[state];
            int stateRow = _stateRows[row * Depth + depth];
            writer.Write(tree.States[state]);
            writer.Write(states.Time[stateRow]);
            writer.Write(states.Reported[stateRow]);
            writer.Write(states.Told[stateRow]);
            writer.Write(states.TaskCount);
            for (int task = 0; task < states.TaskCount; task++)
            {
                writer.Write((byte)states.Status[task * states.Capacity + stateRow]);
            }
        }
    }

    // Lays the saved states back; their tasks heard the agent enter before the save and don't again. A path the tree no longer has starts it again.
    private void LoadStates(ref SaveReader reader, int row, Entity agent)
    {
        int live = reader.ReadInt();
        TreeAgents? run = null;
        if (row >= 0)
        {
            run = _trees[_treeOf[row]];
        }

        bool broken = false;
        int parent = NoState;
        for (int depth = 0; depth < live; depth++)
        {
            Tag name = reader.ReadTag();
            float time = reader.ReadNumber();
            bool reported = reader.ReadBool();
            bool told = reader.ReadBool();
            int taskCount = reader.ReadInt();
            int state = NoState;
            if (run is not null && !broken)
            {
                state = run.Tree.Find(name);
                broken = state < 0 || run.Tree.Parents[state] != parent || run.States[state].TaskCount != taskCount;
            }

            if (run is null || broken)
            {
                for (int task = 0; task < taskCount; task++)
                {
                    reader.ReadByte();
                }

                continue;
            }

            EnterState(row, agent, run, state);
            StateAgents states = run.States[state];
            int stateRow = _stateRows[row * Depth + depth];
            states.Time[stateRow] = time;
            states.Reported[stateRow] = reported;
            states.Told[stateRow] = told;
            for (int task = 0; task < taskCount; task++)
            {
                states.Status[task * states.Capacity + stateRow] = (TaskStatusType)reader.ReadByte();
            }

            parent = state;
        }

        if (run is not null && broken)
        {
            ExitTo(row, agent, run, NoState);
            SelectFrom(row, agent, run, NoState);
        }
    }

    private void SetSavedValues(int row, StateTree tree, ReadOnlySpan<Tag> keys, ReadOnlySpan<BehaviourValue> values)
    {
        for (int i = 0; i < keys.Length; i++)
        {
            int place = tree.FindKey(keys[i]);
            if (place >= 0)
            {
                _values[row * _valueStride + place] = values[i];
            }
        }
    }

    private void WriteValue(SaveWriter writer, BehaviourValue value)
    {
        writer.Write((byte)value.Kind);
        switch (value.Kind)
        {
            case BehaviourValueKindType.Number:
                writer.Write(value.AsNumber);
                break;
            case BehaviourValueKindType.Tag:
                writer.Write(value.AsTag);
                break;
            case BehaviourValueKindType.Entity:
                writer.Write(_names.GetId(value.AsEntity));
                break;
            case BehaviourValueKindType.Point:
                Vector3 point = value.AsPoint;
                writer.Write(point.X);
                writer.Write(point.Y);
                writer.Write(point.Z);
                break;
        }
    }

    private BehaviourValue ReadValue(ref SaveReader reader)
    {
        BehaviourValueKindType kind = (BehaviourValueKindType)reader.ReadByte();
        switch (kind)
        {
            case BehaviourValueKindType.Number:
                return BehaviourValue.From(reader.ReadNumber());
            case BehaviourValueKindType.Tag:
                return BehaviourValue.From(reader.ReadTag());
            case BehaviourValueKindType.Entity:
                EntityId id = reader.ReadId();
                Entity entity = _names.Find(id);
                return BehaviourValue.From(entity);
            case BehaviourValueKindType.Point:
                float x = reader.ReadNumber();
                float y = reader.ReadNumber();
                float z = reader.ReadNumber();
                return BehaviourValue.From(new Vector3(x, y, z));
            default:
                return BehaviourValue.None;
        }
    }

    private void EnsureScratch(int count)
    {
        if (_scratch.Length < count)
        {
            Array.Resize(ref _scratch, Math.Max(count, _scratch.Length * 2));
        }
    }

    private static void Append(ref Entity[] list, ref int count, Entity agent)
    {
        if (count == list.Length)
        {
            Array.Resize(ref list, count * 2);
        }

        list[count] = agent;
        count++;
    }

    private void GrowRows(int capacity)
    {
        Array.Resize(ref _treeOf, capacity);
        Array.Resize(ref _deepest, capacity);
        Array.Resize(ref _started, capacity);
        Array.Resize(ref _nextTurn, capacity);
        Array.Resize(ref _stateRows, capacity * Depth);
        Array.Resize(ref _values, capacity * _valueStride);
    }

    // A tree with more keys than any before widens every agent's values.
    private void Restride(int stride)
    {
        int capacity = _treeOf.Length;
        BehaviourValue[] values = new BehaviourValue[capacity * stride];
        for (int row = 0; row < _agents.Count; row++)
        {
            Array.Copy(_values, row * _valueStride, values, row * stride, _valueStride);
        }

        _values = values;
        _valueStride = stride;
    }

    private BehaviourTask ReadApplyEffects(JsonElement data)
    {
        ApplyEffectsTask task = new ApplyEffectsTask();
        JsonElement effects;
        if (data.TryGetProperty("effects", out effects))
        {
            task.Effects = _rules.ReadEffects(effects);
        }

        return task;
    }

    private BehaviourTask ReadSetValue(JsonElement data)
    {
        SetValueTask task = new SetValueTask();
        JsonElement key;
        if (!data.TryGetProperty("key", out key) || key.ValueKind != JsonValueKind.String)
        {
            throw new JsonException("A setValue task names its key.");
        }

        task.Key = _tags.Declare(key.GetString()!);
        JsonElement value;
        if (data.TryGetProperty("number", out value))
        {
            task.Value = BehaviourValue.From(value.GetSingle());
        }
        else if (data.TryGetProperty("tag", out value))
        {
            Tag tag = _tags.Get(value.GetString() ?? string.Empty);
            task.Value = BehaviourValue.From(tag);
        }
        else if (data.TryGetProperty("point", out value) && value.GetArrayLength() == 3)
        {
            float x = value[0].GetSingle();
            float y = value[1].GetSingle();
            float z = value[2].GetSingle();
            task.Value = BehaviourValue.From(new Vector3(x, y, z));
        }
        else
        {
            throw new JsonException("A setValue task gives a number, a tag or a point.");
        }

        return task;
    }
}
