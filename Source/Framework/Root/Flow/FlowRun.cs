using System;
using System.Collections.Generic;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Flow;

/// <summary>
/// A graph being run: which of its nodes are live, how long each has been, and whom the run is about. Several nodes may be live at
/// once, one for each branch. While a node takes its turn, <see cref="TimeInNode"/>, <see cref="State"/> and <see cref="WakeAfter"/>
/// are about that node.
/// </summary>
public sealed class FlowRun
{
    /// <summary>How many nodes one run may take in one frame; more is taken for a loop of nodes that never wait.</summary>
    public const int MaxSteps = 1000;

    public readonly FlowGraph Graph;

    private readonly FlowManager _owner;
    private readonly RuleContext _context;
    private int[] _nodes = new int[4];
    private float[] _seconds = new float[4];
    private long[] _states = new long[4];
    private double[] _wake = new double[4];
    private bool[] _fresh = new bool[4];
    private int _liveCount;
    private int[] _outputs = new int[4];
    private int _outputCount;
    private int _current = -1;
    private double _now;
    private bool _finished;
    private readonly List<FlowLink> _late = new List<FlowLink>();

    internal FlowRun(FlowManager owner, FlowGraph graph, in RuleContext context)
    {
        _owner = owner;
        Graph = graph;
        _context = context;
    }

    public RuleContext Context
    {
        get
        {
            return _context;
        }
    }

    public bool IsFinished
    {
        get
        {
            return _finished;
        }
    }

    /// <summary>
    /// Whether a save laid it back with none of its nodes in the graph any more: it takes no turns and stays among the running, for its
    /// owner to stop or start again.
    /// </summary>
    public bool IsLost { get; internal set; }

    /// <summary>How long the node taking its turn has been live.</summary>
    public float TimeInNode
    {
        get
        {
            return _seconds[CurrentSlot()];
        }
    }

    /// <summary>Eight bytes the node taking its turn keeps in this run, kept in saves.</summary>
    public ref long State
    {
        get
        {
            return ref _states[CurrentSlot()];
        }
    }

    internal int LiveCount
    {
        get
        {
            return _liveCount;
        }
    }

    public bool IsLive(FlowNode? node)
    {
        if (node is null)
        {
            return false;
        }

        return FindSlot(node.Index) >= 0;
    }

    /// <summary>The node taking its turn, if it waits on time, is asked again once this many seconds have passed.</summary>
    public void WakeAfter(float seconds)
    {
        _wake[CurrentSlot()] = _now + seconds;
    }

    /// <summary>
    /// Follows an output of the node. From the node's own turn it chooses the outputs it leaves by; from outside (a choice made in a
    /// dialogue) the live node leaves at once, and the nodes it leads to take their turns at the next update; asked by another node's
    /// turn, it leaves as the update ends.
    /// </summary>
    public void Continue(FlowNode from, int output)
    {
        if (_current >= 0 && _nodes[_current] == from.Index)
        {
            if (_outputCount == _outputs.Length)
            {
                Array.Resize(ref _outputs, _outputCount * 2);
            }

            _outputs[_outputCount] = output;
            _outputCount++;
            return;
        }

        if (_current >= 0)
        {
            _late.Add(new FlowLink(from.Index, output, -1));
            return;
        }

        int slot = FindSlot(from.Index);
        if (slot < 0 || _finished)
        {
            return;
        }

        from.Leave(this);
        RemoveSlot(slot);
        Follow(from.Index, output);
    }

    /// <summary>Ends the run: every live node leaves.</summary>
    public void Finish()
    {
        if (_finished)
        {
            return;
        }

        _finished = true;
        if (_current < 0)
        {
            LeaveAll();
        }
    }

    internal void Begin()
    {
        Activate(Graph.Start);
    }

    internal void Step(float seconds, bool factsChanged, double now)
    {
        if (_finished || IsLost)
        {
            return;
        }

        _now = now;
        for (int i = 0; i < _liveCount; i++)
        {
            if (!_fresh[i])
            {
                _seconds[i] += seconds;
            }
        }

        int steps = 0;
        int slot = 0;
        while (slot < _liveCount && !_finished)
        {
            if (!IsDue(slot, factsChanged))
            {
                slot++;
                continue;
            }

            steps++;
            if (steps > MaxSteps)
            {
                _owner.WarnLoop(this);
                break;
            }

            if (!Run(slot, seconds))
            {
                slot++;
            }
        }

        for (int i = 0; i < _late.Count; i++)
        {
            FlowLink late = _late[i];
            Continue(Graph.Nodes[late.From], late.Output);
        }

        _late.Clear();
        if (_finished)
        {
            LeaveAll();
        }
        else if (_liveCount == 0)
        {
            _finished = true;
        }
    }

    internal void Stop()
    {
        if (!_finished)
        {
            _finished = true;
            LeaveAll();
        }
    }

    internal int GetLiveNode(int slot)
    {
        return _nodes[slot];
    }

    internal float GetSeconds(int slot)
    {
        return _seconds[slot];
    }

    internal long GetState(int slot)
    {
        return _states[slot];
    }

    internal double GetWake(int slot)
    {
        return _wake[slot];
    }

    internal bool IsFresh(int slot)
    {
        return _fresh[slot];
    }

    /// <summary>A live node as a save kept it; <see cref="FlowNode.Resume"/> is told.</summary>
    internal void Restore(int node, float seconds, long state, double wake, bool fresh)
    {
        int slot = AddSlot(node);
        _seconds[slot] = seconds;
        _states[slot] = state;
        _wake[slot] = wake;
        _fresh[slot] = fresh;
        if (!fresh)
        {
            _current = slot;
            Graph.Nodes[node].Resume(this);
            _current = -1;
        }
    }

    // One node's turn; true when it was done and its slot was taken away.
    private bool Run(int slot, float seconds)
    {
        FlowNode node = Graph.Nodes[_nodes[slot]];
        _current = slot;
        _outputCount = 0;
        if (_fresh[slot])
        {
            _fresh[slot] = false;
            _wake[slot] = _now;
            node.Enter(this);
        }

        FlowStatusType status = node.Update(this, seconds);
        _current = -1;
        if (status == FlowStatusType.Waiting && !_finished)
        {
            return false;
        }

        node.Leave(this);
        RemoveSlot(slot);
        if (_finished)
        {
            return true;
        }

        if (_outputCount == 0)
        {
            Follow(node.Index, 0);
        }
        else
        {
            int count = _outputCount;
            for (int i = 0; i < count; i++)
            {
                Follow(node.Index, _outputs[i]);
            }
        }

        return true;
    }

    private void Follow(int node, int output)
    {
        ReadOnlySpan<FlowLink> links = Graph.GetLinks(node);
        for (int i = 0; i < links.Length; i++)
        {
            if (links[i].Output == output)
            {
                Activate(links[i].To);
            }
        }
    }

    // A node becomes live, to take its first turn as soon as the run steps; a node live already stays as it is.
    private void Activate(int node)
    {
        if (FindSlot(node) >= 0)
        {
            return;
        }

        int slot = AddSlot(node);
        _fresh[slot] = true;
    }

    private bool IsDue(int slot, bool factsChanged)
    {
        if (_fresh[slot])
        {
            return true;
        }

        FlowWaitType wait = Graph.Nodes[_nodes[slot]].WaitsOn;
        switch (wait)
        {
            case FlowWaitType.EveryFrame:
                return true;
            case FlowWaitType.Facts:
                return factsChanged;
            case FlowWaitType.Time:
                return _now >= _wake[slot];
            default:
                return false;
        }
    }

    private void LeaveAll()
    {
        while (_liveCount > 0)
        {
            int slot = _liveCount - 1;
            FlowNode node = Graph.Nodes[_nodes[slot]];
            bool entered = !_fresh[slot];
            _liveCount = slot;
            if (entered)
            {
                node.Leave(this);
            }
        }
    }

    private int AddSlot(int node)
    {
        if (_liveCount == _nodes.Length)
        {
            int size = _liveCount * 2;
            Array.Resize(ref _nodes, size);
            Array.Resize(ref _seconds, size);
            Array.Resize(ref _states, size);
            Array.Resize(ref _wake, size);
            Array.Resize(ref _fresh, size);
        }

        int slot = _liveCount;
        _liveCount++;
        _nodes[slot] = node;
        _seconds[slot] = 0;
        _states[slot] = 0;
        _wake[slot] = _now;
        _fresh[slot] = false;
        return slot;
    }

    // The last live node moves into the gap.
    private void RemoveSlot(int slot)
    {
        int last = _liveCount - 1;
        _nodes[slot] = _nodes[last];
        _seconds[slot] = _seconds[last];
        _states[slot] = _states[last];
        _wake[slot] = _wake[last];
        _fresh[slot] = _fresh[last];
        _liveCount = last;
    }

    private int FindSlot(int node)
    {
        for (int i = 0; i < _liveCount; i++)
        {
            if (_nodes[i] == node)
            {
                return i;
            }
        }

        return -1;
    }

    private int CurrentSlot()
    {
        if (_current < 0)
        {
            throw new InvalidOperationException("No node of this run is taking its turn.");
        }

        return _current;
    }
}
