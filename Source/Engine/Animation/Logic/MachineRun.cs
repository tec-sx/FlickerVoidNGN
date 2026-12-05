namespace FlickerVoid.Engine.Animation.Logic;

/// <summary>
/// One character's play of a machine: the state it is in (none before its first step), the seconds since it entered, how long each
/// transition out has held, the motion entry it plays, and whether a transition between motions plays before it.
/// </summary>
internal sealed class MachineRun(StateMachine machine)
{
    public StateMachine Machine { get; } = machine;

    public int State { get; set; } = -1;

    public float Time { get; set; }

    public float[] Held { get; } = new float[machine.MostOutgoing];

    public MotionEntry? Entry { get; set; }

    /// <summary>The name of what plays: the entry's, or the path of a transition or a file the state plays straight.</summary>
    public string Playing { get; set; } = "";

    public bool InTransition { get; set; }

    public MachineSnapshot Snapshot()
    {
        string state = State >= 0 ? Machine.States[State] : "";
        string entry = Entry?.Name ?? "";
        return new MachineSnapshot(state, Time, [.. Held], entry, Playing, InTransition);
    }
}
