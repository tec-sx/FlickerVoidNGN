namespace Straylight.Framework.Gameplay.Animation.Logic;

/// <summary>
/// One character's play of a machine: the state it is in (none before its first step), the seconds since it entered, how long each
/// transition out has held, the motion entry it plays (and the timeline it plays for it, and whether that ended), and whether a
/// transition between motions plays before it.
/// </summary>
internal sealed class MachineRun
{
    public readonly StateMachine Machine;

    public int State = -1;

    public float Time;

    public readonly float[] Held;

    public MotionEntry? Entry;

    /// <summary>The name of what plays: the entry's, or the path of a transition or a file the state plays straight.</summary>
    public string Playing = "";

    public bool InTransition;

    /// <summary>The timeline the entry plays, by name; empty for an entry that plays a file.</summary>
    public string Timeline = "";

    public bool TimelineEnded;

    /// <summary>Called as the timeline the entry plays ends.</summary>
    public void EndTimeline()
    {
        TimelineEnded = true;
    }

    public MachineSnapshot Snapshot()
    {
        string state = State >= 0 ? Machine.States[State] : "";
        string entry = Entry?.Name ?? "";
        return new MachineSnapshot(state, Time, (float[])Held.Clone(), entry, Playing, InTransition);
    }

    public MachineRun(StateMachine machine)
    {
        Machine = machine;
        Held = new float[Machine.MostOutgoing];
    }
}
