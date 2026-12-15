namespace Straylight.Framework.Gameplay.Animation.Logic;

/// <summary>A machine's play as plain data, by names, which a save keeps and a load gives back.</summary>
public sealed class MachineSnapshot
{
    public readonly string State;

    public readonly float Time;

    public readonly float[] Held;

    public readonly string Entry;

    public readonly string Playing;

    public readonly bool InTransition;

    public MachineSnapshot(string state, float time, float[] held, string entry, string playing, bool inTransition)
    {
        State = state;
        Time = time;
        Held = held;
        Entry = entry;
        Playing = playing;
        InTransition = inTransition;
    }
}
