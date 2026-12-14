namespace FlickerVoid.EngineLegacy.Animation.Logic;

/// <summary>
/// A setup's machine compiled once for every character of the setup: its states by index, the state it starts in, and the
/// transitions out of each state, groups and any-state arrows spread to their states, the highest priority first, then the
/// file's order.
/// </summary>
public sealed class StateMachine
{
    private readonly string[] _states;
    private readonly SetupState[] _definitions;
    private readonly SetupTransition[] _transitions;
    private readonly int[] _targets;
    private readonly int[][] _outgoing;

    private StateMachine(string name, string scope, string[] states, SetupState[] definitions, int entry, SetupTransition[] transitions, int[] targets, int[][] outgoing)
    {
        Name = name;
        Scope = scope;
        _states = states;
        _definitions = definitions;
        Entry = entry;
        _transitions = transitions;
        _targets = targets;
        _outgoing = outgoing;
    }

    public string Name { get; }

    /// <summary>The scope the machine plays into.</summary>
    public string Scope { get; }

    public IReadOnlyList<string> States => _states;

    public int Entry { get; }

    /// <summary>The most transitions out of any one state, the room a character's held timers need.</summary>
    public int MostOutgoing { get; private init; }

    public int FindState(string name) => Array.IndexOf(_states, name);

    public SetupState GetState(int state) => _definitions[state];

    /// <summary>The motion the state plays: its own, else its name.</summary>
    public string GetMotion(int state)
    {
        string motion = _definitions[state].Motion;
        if (motion.Length == 0)
        {
            return _states[state];
        }

        return motion;
    }

    /// <summary>The transitions out of the state, by their index, in the order they are tried.</summary>
    public ReadOnlySpan<int> GetOutgoing(int state) => _outgoing[state];

    public SetupTransition GetTransition(int transition) => _transitions[transition];

    public int GetTarget(int transition) => _targets[transition];

    /// <summary>
    /// The machine of the setup compiled, playing into one of <paramref name="scopes"/>; throws <see cref="InvalidDataException"/>
    /// for a machine without states, or naming a scope, state or group it doesn't have.
    /// </summary>
    public static StateMachine Compile(string name, SetupMachine machine, IReadOnlyList<string> scopes)
    {
        string scope = machine.Scope.Length == 0 ? name : machine.Scope;
        if (!scopes.Contains(scope))
        {
            throw new InvalidDataException($"Machine {name} plays into {scope}, which isn't one of the setup's scopes.");
        }

        if (machine.States.Count == 0)
        {
            throw new InvalidDataException($"Machine {name} has no states.");
        }

        string[] states = [.. machine.States.Keys];
        SetupState[] definitions = [.. machine.States.Values];
        int entry = 0;
        if (machine.Entry.Length > 0)
        {
            entry = Array.IndexOf(states, machine.Entry);
            if (entry < 0)
            {
                throw new InvalidDataException($"Machine {name} starts in {machine.Entry}, which isn't one of its states.");
            }
        }

        foreach ((string group, List<string> members) in machine.Groups)
        {
            foreach (string member in members)
            {
                if (!states.Contains(member))
                {
                    throw new InvalidDataException($"Machine {name}'s group {group} holds {member}, which isn't one of its states.");
                }
            }
        }

        SetupTransition[] transitions = [.. machine.Transitions];
        int[] targets = new int[transitions.Length];
        List<int>[] outgoing = new List<int>[states.Length];
        for (int state = 0; state < states.Length; state++)
        {
            outgoing[state] = [];
        }

        for (int index = 0; index < transitions.Length; index++)
        {
            SetupTransition transition = transitions[index];
            targets[index] = Array.IndexOf(states, transition.To);
            if (targets[index] < 0)
            {
                throw new InvalidDataException($"Machine {name} has a transition to {transition.To}, which isn't one of its states.");
            }

            bool[] leaves = FindSources(name, transition.From, states, machine.Groups);
            for (int state = 0; state < states.Length; state++)
            {
                if (leaves[state] && state != targets[index])
                {
                    outgoing[state].Add(index);
                }
            }
        }

        int[][] ordered = new int[states.Length][];
        int most = 0;
        for (int state = 0; state < states.Length; state++)
        {
            ordered[state] = [.. outgoing[state].OrderByDescending(index => transitions[index].Priority)];
            most = Math.Max(most, ordered[state].Length);
        }

        return new StateMachine(name, scope, states, definitions, entry, transitions, targets, ordered) { MostOutgoing = most };
    }

    /// <summary>Which states a transition leaves: the one named, the group's, or every state for no name.</summary>
    private static bool[] FindSources(string name, string from, string[] states, Dictionary<string, List<string>> groups)
    {
        bool[] leaves = new bool[states.Length];
        if (from.Length == 0)
        {
            Array.Fill(leaves, true);
            return leaves;
        }

        int state = Array.IndexOf(states, from);
        if (state >= 0)
        {
            leaves[state] = true;
            return leaves;
        }

        if (!groups.TryGetValue(from, out List<string>? members))
        {
            throw new InvalidDataException($"Machine {name} has a transition from {from}, which is neither one of its states nor a group.");
        }

        foreach (string member in members)
        {
            int index = Array.IndexOf(states, member);
            leaves[index] = true;
        }

        return leaves;
    }
}
