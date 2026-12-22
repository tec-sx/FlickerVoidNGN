using System;
using System.Collections.Generic;
using System.IO;

namespace Straylight.Framework.Gameplay.Animation.Logic;

/// <summary>
/// A setup's machine compiled once for every actor of the setup: its states by index, the state it starts in, and the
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

    public readonly string Name;

    /// <summary>The scope the machine plays into.</summary>
    public readonly string Scope;

    public IReadOnlyList<string> States => _states;

    public readonly int Entry;

    /// <summary>The most transitions out of any one state, the room an actor's held timers need.</summary>
    public int MostOutgoing { get; private set; }

    public int FindState(string name)
    {
        return Array.IndexOf(_states, name);
    }

    public SetupState GetState(int state)
    {
        return _definitions[state];
    }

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
    public ReadOnlySpan<int> GetOutgoing(int state)
    {
        return _outgoing[state];
    }

    public SetupTransition GetTransition(int transition)
    {
        return _transitions[transition];
    }

    public int GetTarget(int transition)
    {
        return _targets[transition];
    }

    /// <summary>
    /// The machine of the setup compiled, playing into one of <paramref name="scopes"/>; throws <see cref="InvalidDataException"/>
    /// for a machine without states, or naming a scope, state or group it doesn't have.
    /// </summary>
    public static StateMachine Compile(string name, SetupMachine machine, IReadOnlyList<string> scopes)
    {
        string scope = machine.Scope.Length == 0 ? name : machine.Scope;
        if (!Contains(scopes, scope))
        {
            throw new InvalidDataException("Machine " + name + " plays into " + scope + ", which isn't one of the setup's scopes.");
        }

        if (machine.States.Count == 0)
        {
            throw new InvalidDataException("Machine " + name + " has no states.");
        }

        string[] states = new string[machine.States.Count];
        SetupState[] definitions = new SetupState[machine.States.Count];
        int at = 0;
        foreach (KeyValuePair<string, SetupState> pair in machine.States)
        {
            states[at] = pair.Key;
            definitions[at] = pair.Value;
            at++;
        }

        int entry = 0;
        if (machine.Entry.Length > 0)
        {
            entry = Array.IndexOf(states, machine.Entry);
            if (entry < 0)
            {
                throw new InvalidDataException("Machine " + name + " starts in " + machine.Entry + ", which isn't one of its states.");
            }
        }

        foreach (KeyValuePair<string, List<string>> pair in machine.Groups)
        {
            string group = pair.Key;
            List<string> members = pair.Value;
            foreach (string member in members)
            {
                if (Array.IndexOf(states, member) < 0)
                {
                    throw new InvalidDataException("Machine " + name + "'s group " + group + " holds " + member + ", which isn't one of its states.");
                }
            }
        }

        SetupTransition[] transitions = machine.Transitions.ToArray();
        int[] targets = new int[transitions.Length];
        List<int>[] outgoing = new List<int>[states.Length];
        for (int state = 0; state < states.Length; state++)
        {
            outgoing[state] = new List<int>();
        }

        for (int index = 0; index < transitions.Length; index++)
        {
            SetupTransition transition = transitions[index];
            targets[index] = Array.IndexOf(states, transition.To);
            if (targets[index] < 0)
            {
                throw new InvalidDataException("Machine " + name + " has a transition to " + transition.To + ", which isn't one of its states.");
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
            ordered[state] = OrderByPriority(outgoing[state], transitions);
            most = Math.Max(most, ordered[state].Length);
        }

        return new StateMachine(name, scope, states, definitions, entry, transitions, targets, ordered) { MostOutgoing = most };
    }

    private static bool Contains(IReadOnlyList<string> names, string name)
    {
        for (int index = 0; index < names.Count; index++)
        {
            if (names[index] == name)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The transitions, the highest priority first; equals keep the file's order.</summary>
    private static int[] OrderByPriority(List<int> outgoing, SetupTransition[] transitions)
    {
        int[] ordered = new int[outgoing.Count];
        for (int index = 0; index < ordered.Length; index++)
        {
            int transition = outgoing[index];
            int at = index;
            while (at > 0 && transitions[ordered[at - 1]].Priority < transitions[transition].Priority)
            {
                ordered[at] = ordered[at - 1];
                at--;
            }

            ordered[at] = transition;
        }

        return ordered;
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

        List<string>? members;
        if (!groups.TryGetValue(from, out members))
        {
            throw new InvalidDataException("Machine " + name + " has a transition from " + from + ", which is neither one of its states nor a group.");
        }

        foreach (string member in members)
        {
            int index = Array.IndexOf(states, member);
            leaves[index] = true;
        }

        return leaves;
    }
}
