using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Behaviour;

/// <summary>
/// A tree of states as read from its file (<c>.slstates</c>), shared by every agent that runs it: states in a hierarchy, each with
/// its tasks, the conditions to be chosen and its transitions. The states are laid out in tree order, so everything under a state is
/// the run from its number to its end. A flat tree is a state machine; choosing the first child whose conditions hold makes the
/// choices of a behaviour tree (Epic's State Tree, 2022).
/// </summary>
public sealed class StateTree
{
    /// <summary>How deep states may nest.</summary>
    public const int MaxDepth = 8;

    /// <summary>Seconds between an agent's turns when the file names none.</summary>
    public const float DefaultTurnSeconds = 0.5f;

    private static readonly JsonReaderOptions ReaderOptions = CreateReaderOptions();

    public readonly string Path;

    /// <summary>Seconds between an agent's turns, when its turn transitions are asked.</summary>
    public readonly float TurnSeconds;

    /// <summary>The keys of an agent's values, by place.</summary>
    public readonly Tag[] Keys;

    /// <summary>The place of the key whose entity conditions are about, or -1.</summary>
    public readonly int TargetKey;

    /// <summary>The state names, by number.</summary>
    public readonly Tag[] States;

    /// <summary>Each state's parent, -1 for the top ones.</summary>
    public readonly int[] Parents;

    public readonly int[] Depths;

    /// <summary>One past the last state under each state.</summary>
    public readonly int[] Ends;

    /// <summary>What must hold for a state to be chosen among its siblings.</summary>
    public readonly ConditionSet[] Conditions;

    public readonly BehaviourTask[] Tasks;
    public readonly StateTransition[] Transitions;

    /// <summary>Every signal some transition listens for.</summary>
    public readonly Tag[] Signals;

    /// <summary>Whether a transition waits for turns; agents of a tree with none take no turns.</summary>
    public readonly bool HasTurns;

    internal int Slot = -1;

    private readonly int[] _firstTask;
    private readonly int[] _firstTransition;

    private StateTree(string path, float turnSeconds, Tag[] keys, int targetKey, Building building)
    {
        Path = path;
        TurnSeconds = turnSeconds;
        Keys = keys;
        TargetKey = targetKey;
        int count = building.States.Count;
        States = building.States.ToArray();
        Parents = building.Parents.ToArray();
        Depths = building.Depths.ToArray();
        Ends = building.Ends.ToArray();
        Conditions = building.Conditions.ToArray();
        Tasks = building.Tasks.ToArray();
        _firstTask = building.FirstTask.ToArray();
        _firstTransition = new int[count + 1];
        StateTransition[] transitions = new StateTransition[building.Transitions.Count];
        List<Tag> signals = new List<Tag>();
        bool hasTurns = false;
        for (int state = 0; state < count; state++)
        {
            _firstTransition[state] = building.TransitionFirst[state];
        }

        _firstTransition[count] = transitions.Length;
        for (int i = 0; i < transitions.Length; i++)
        {
            PendingTransition pending = building.Transitions[i];
            int to = ResolveTarget(building, pending.To);
            transitions[i] = new StateTransition(to, pending.Trigger, pending.Signal, pending.Conditions);
            if (pending.Trigger == TransitionTriggerType.Turn)
            {
                hasTurns = true;
            }

            if (pending.Trigger == TransitionTriggerType.Signal && !signals.Contains(pending.Signal))
            {
                signals.Add(pending.Signal);
            }
        }

        Transitions = transitions;
        Signals = signals.ToArray();
        HasTurns = hasTurns;
    }

    public int Count
    {
        get
        {
            return States.Length;
        }
    }

    public ReadOnlySpan<BehaviourTask> GetTasks(int state)
    {
        int first = _firstTask[state];
        return new ReadOnlySpan<BehaviourTask>(Tasks, first, _firstTask[state + 1] - first);
    }

    public ReadOnlySpan<StateTransition> GetTransitions(int state)
    {
        int first = _firstTransition[state];
        return new ReadOnlySpan<StateTransition>(Transitions, first, _firstTransition[state + 1] - first);
    }

    /// <summary>The state's number, or -1.</summary>
    public int Find(Tag state)
    {
        return Array.IndexOf(States, state);
    }

    /// <summary>The key's place, or -1.</summary>
    public int FindKey(Tag key)
    {
        return Array.IndexOf(Keys, key);
    }

    /// <summary>True when <paramref name="state"/> is <paramref name="ancestor"/> or under it.</summary>
    public bool IsUnder(int state, int ancestor)
    {
        return state >= ancestor && state < Ends[ancestor];
    }

    /// <summary>The state's ancestor at the depth, itself at its own depth.</summary>
    public int GetAncestor(int state, int depth)
    {
        int found = state;
        while (Depths[found] > depth)
        {
            found = Parents[found];
        }

        return found;
    }

    /// <summary>The deepest state both are in or under, -1 when they share none; either may be -1.</summary>
    public int GetCommonAncestor(int first, int second)
    {
        if (first < 0 || second < 0)
        {
            return -1;
        }

        int a = first;
        int b = second;
        while (Depths[a] > Depths[b])
        {
            a = Parents[a];
        }

        while (Depths[b] > Depths[a])
        {
            b = Parents[b];
        }

        while (a != b)
        {
            a = Parents[a];
            b = Parents[b];
            if (a < 0 || b < 0)
            {
                return -1;
            }
        }

        return a;
    }

    /// <summary>Reads a tree's text; a broken one, or one naming a task nobody declared, throws <see cref="InvalidDataException"/>.</summary>
    public static StateTree Read(ReadOnlySpan<byte> json, string path, BehaviourTaskTypes types, RuleTypes rules, TagRegistry tags)
    {
        try
        {
            Utf8JsonReader reader = new Utf8JsonReader(json, ReaderOptions);
            JsonElement root = JsonElement.ParseValue(ref reader);
            return Read(root, path, types, rules, tags);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException(path + ": " + exception.Message, exception);
        }
        catch (KeyNotFoundException exception)
        {
            throw new InvalidDataException(path + ": " + exception.Message, exception);
        }
    }

    private static StateTree Read(JsonElement root, string path, BehaviourTaskTypes types, RuleTypes rules, TagRegistry tags)
    {
        JsonElement states;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("states", out states) || states.ValueKind != JsonValueKind.Array || states.GetArrayLength() == 0)
        {
            throw new InvalidDataException(path + ": a state tree has a list of states.");
        }

        float turnSeconds = DefaultTurnSeconds;
        JsonElement turn;
        if (root.TryGetProperty("turnSeconds", out turn) && turn.ValueKind == JsonValueKind.Number)
        {
            turnSeconds = turn.GetSingle();
        }

        Tag[] keys = ReadKeys(root, tags);
        int targetKey = -1;
        JsonElement target;
        if (root.TryGetProperty("targetKey", out target) && target.ValueKind == JsonValueKind.String)
        {
            Tag key = tags.Declare(target.GetString()!);
            targetKey = Array.IndexOf(keys, key);
            if (targetKey < 0)
            {
                throw new InvalidDataException(path + ": the target key '" + target.GetString() + "' is not one of the tree's keys.");
            }
        }

        Building building = new Building(path, types, rules, tags);
        building.ReadStates(states, -1, 0);
        building.FirstTask.Add(building.Tasks.Count);
        return new StateTree(path, turnSeconds, keys, targetKey, building);
    }

    private static Tag[] ReadKeys(JsonElement root, TagRegistry tags)
    {
        JsonElement list;
        if (!root.TryGetProperty("keys", out list) || list.ValueKind != JsonValueKind.Array)
        {
            return Array.Empty<Tag>();
        }

        Tag[] keys = new Tag[list.GetArrayLength()];
        int i = 0;
        foreach (JsonElement key in list.EnumerateArray())
        {
            keys[i] = tags.Declare(key.GetString() ?? string.Empty);
            i++;
        }

        return keys;
    }

    private static int ResolveTarget(Building building, string to)
    {
        if (to == "root")
        {
            return StateTransition.ToTop;
        }

        if (to == "end")
        {
            return StateTransition.ToEnd;
        }

        int found;
        if (!building.ByName.TryGetValue(to, out found))
        {
            throw new InvalidDataException(building.Path + ": no state is named '" + to + "'.");
        }

        return found;
    }

    private static JsonReaderOptions CreateReaderOptions()
    {
        JsonReaderOptions options = new JsonReaderOptions();
        options.CommentHandling = JsonCommentHandling.Skip;
        options.AllowTrailingCommas = true;
        return options;
    }

    private struct PendingTransition
    {
        public string To;
        public TransitionTriggerType Trigger;
        public Tag Signal;
        public ConditionSet Conditions;
    }

    // The tree as it is read, state by state in tree order.
    private sealed class Building
    {
        public readonly string Path;
        public readonly List<Tag> States = new List<Tag>();
        public readonly List<int> Parents = new List<int>();
        public readonly List<int> Depths = new List<int>();
        public readonly List<int> Ends = new List<int>();
        public readonly List<ConditionSet> Conditions = new List<ConditionSet>();
        public readonly List<BehaviourTask> Tasks = new List<BehaviourTask>();
        public readonly List<int> FirstTask = new List<int>();
        public readonly List<PendingTransition> Transitions = new List<PendingTransition>();
        public readonly List<int> TransitionFirst = new List<int>();
        public readonly Dictionary<string, int> ByName = new Dictionary<string, int>(StringComparer.Ordinal);

        private readonly BehaviourTaskTypes _types;
        private readonly RuleTypes _rules;
        private readonly TagRegistry _tags;

        public Building(string path, BehaviourTaskTypes types, RuleTypes rules, TagRegistry tags)
        {
            Path = path;
            _types = types;
            _rules = rules;
            _tags = tags;
        }

        public void ReadStates(JsonElement list, int parent, int depth)
        {
            if (depth >= MaxDepth)
            {
                throw new InvalidDataException(Path + ": states nest deeper than " + MaxDepth + ".");
            }

            foreach (JsonElement data in list.EnumerateArray())
            {
                ReadState(data, parent, depth);
            }
        }

        // A state's tasks and transitions are read before its children's, so each state's are one run, in state order.
        private void ReadState(JsonElement data, int parent, int depth)
        {
            JsonElement nameValue;
            if (data.ValueKind != JsonValueKind.Object || !data.TryGetProperty("name", out nameValue) || nameValue.ValueKind != JsonValueKind.String)
            {
                throw new InvalidDataException(Path + ": state " + States.Count + " has no name.");
            }

            string name = nameValue.GetString()!;
            int state = States.Count;
            if (!ByName.TryAdd(name, state))
            {
                throw new InvalidDataException(Path + ": two states are named '" + name + "'.");
            }

            States.Add(_tags.Declare(name));
            Parents.Add(parent);
            Depths.Add(depth);
            Ends.Add(state + 1);
            Conditions.Add(ReadConditions(data));
            FirstTask.Add(Tasks.Count);
            JsonElement tasks;
            if (data.TryGetProperty("tasks", out tasks) && tasks.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement task in tasks.EnumerateArray())
                {
                    Tasks.Add(ReadTask(task));
                }
            }

            TransitionFirst.Add(Transitions.Count);
            JsonElement transitions;
            if (data.TryGetProperty("transitions", out transitions) && transitions.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement transition in transitions.EnumerateArray())
                {
                    Transitions.Add(ReadTransition(transition));
                }
            }

            JsonElement children;
            if (data.TryGetProperty("children", out children) && children.ValueKind == JsonValueKind.Array)
            {
                ReadStates(children, state, depth + 1);
            }

            Ends[state] = States.Count;
        }

        private BehaviourTask ReadTask(JsonElement data)
        {
            JsonElement type;
            if (data.ValueKind != JsonValueKind.Object || !data.TryGetProperty("type", out type) || type.ValueKind != JsonValueKind.String)
            {
                throw new InvalidDataException(Path + ": a task in state " + (States.Count - 1) + " has no type.");
            }

            return _types.Read(type.GetString()!, data);
        }

        private PendingTransition ReadTransition(JsonElement data)
        {
            JsonElement to;
            if (data.ValueKind != JsonValueKind.Object || !data.TryGetProperty("to", out to) || to.ValueKind != JsonValueKind.String)
            {
                throw new InvalidDataException(Path + ": a transition in state " + (States.Count - 1) + " has no target.");
            }

            PendingTransition transition = new PendingTransition();
            transition.To = to.GetString()!;
            transition.Trigger = TransitionTriggerType.Turn;
            transition.Conditions = ReadConditions(data);
            JsonElement on;
            bool hasOn = data.TryGetProperty("on", out on);
            JsonElement signal;
            bool hasSignal = data.TryGetProperty("signal", out signal);
            if (hasOn && hasSignal)
            {
                throw new InvalidDataException(Path + ": a transition waits for an end or a signal, not both.");
            }

            if (hasOn)
            {
                transition.Trigger = ReadTrigger(on.GetString());
            }

            if (hasSignal)
            {
                transition.Trigger = TransitionTriggerType.Signal;
                transition.Signal = _tags.Declare(signal.GetString() ?? string.Empty);
            }

            return transition;
        }

        private TransitionTriggerType ReadTrigger(string? on)
        {
            switch (on)
            {
                case "succeeded":
                    return TransitionTriggerType.Succeeded;
                case "failed":
                    return TransitionTriggerType.Failed;
                case "completed":
                    return TransitionTriggerType.Completed;
                default:
                    throw new InvalidDataException(Path + ": a transition is on succeeded, failed or completed, not '" + on + "'.");
            }
        }

        private ConditionSet ReadConditions(JsonElement data)
        {
            JsonElement conditions;
            if (data.TryGetProperty("conditions", out conditions))
            {
                return _rules.ReadConditions(conditions);
            }

            return ConditionSet.Empty;
        }
    }
}
