using System;
using System.Runtime.CompilerServices;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Behaviour;

/// <summary>
/// The agents in one state of one tree, packed with no gaps: each one's time in the state, its tasks' status (task by task, so a
/// task's statuses are one run), whether its tasks were told it entered and whether its end was reported. Who entered and left since
/// the tasks were last told waits in two lists.
/// </summary>
internal sealed class StateAgents
{
    public readonly int Tree;
    public readonly int State;
    public readonly int Depth;
    public readonly int TaskCount;

    public Entity[] Agents;
    public float[] Time;
    public TaskStatusType[] Status;
    public bool[] Told;
    public bool[] Reported;
    public int Count;

    public Entity[] Entering = new Entity[4];
    public int EnteringCount;
    public Entity[] Leaving = new Entity[4];
    public int LeavingCount;

    /// <summary>Whether the manager has it among the states with news for their tasks.</summary>
    public bool Listed;

    public StateAgents(int tree, int state, int depth, int taskCount)
    {
        Tree = tree;
        State = state;
        Depth = depth;
        TaskCount = taskCount;
        Agents = new Entity[4];
        Time = new float[4];
        Status = new TaskStatusType[4 * Math.Max(taskCount, 1)];
        Told = new bool[4];
        Reported = new bool[4];
    }

    public int Capacity
    {
        get
        {
            return Agents.Length;
        }
    }

    /// <summary>The task's statuses, by row.</summary>
    public Span<TaskStatusType> GetStatus(int task)
    {
        return new Span<TaskStatusType>(Status, task * Agents.Length, Count);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int Add(Entity agent)
    {
        int row = Count;
        if (row == Agents.Length)
        {
            Grow();
        }

        Agents[row] = agent;
        Time[row] = 0;
        Told[row] = false;
        Reported[row] = false;
        int capacity = Agents.Length;
        for (int task = 0; task < TaskCount; task++)
        {
            Status[task * capacity + row] = TaskStatusType.Running;
        }

        Count = row + 1;
        return row;
    }

    /// <summary>Takes the row away and moves the last into it; the agent moved, or none when the row was last.</summary>
    public Entity RemoveAt(int row)
    {
        int last = Count - 1;
        Count = last;
        if (row == last)
        {
            return Entity.None;
        }

        Entity moved = Agents[last];
        Agents[row] = moved;
        Time[row] = Time[last];
        Told[row] = Told[last];
        Reported[row] = Reported[last];
        int capacity = Agents.Length;
        for (int task = 0; task < TaskCount; task++)
        {
            int block = task * capacity;
            Status[block + row] = Status[block + last];
        }

        return moved;
    }

    public void AddEntering(Entity agent)
    {
        if (EnteringCount == Entering.Length)
        {
            Array.Resize(ref Entering, EnteringCount * 2);
        }

        Entering[EnteringCount] = agent;
        EnteringCount++;
    }

    public void AddLeaving(Entity agent)
    {
        if (LeavingCount == Leaving.Length)
        {
            Array.Resize(ref Leaving, LeavingCount * 2);
        }

        Leaving[LeavingCount] = agent;
        LeavingCount++;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void Grow()
    {
        int old = Agents.Length;
        int capacity = old * 2;
        Array.Resize(ref Agents, capacity);
        Array.Resize(ref Time, capacity);
        Array.Resize(ref Told, capacity);
        Array.Resize(ref Reported, capacity);
        TaskStatusType[] status = new TaskStatusType[capacity * Math.Max(TaskCount, 1)];
        for (int task = 0; task < TaskCount; task++)
        {
            Array.Copy(Status, task * old, status, task * capacity, old);
        }

        Status = status;
    }
}
