using System.Collections.Generic;

namespace Straylight.Framework.Gameplay.Animation.Logic;

/// <summary>A character's logic as plain data: each machine's play, by the machine's name, and each bound parameter's smoothed value.</summary>
public sealed class LogicSnapshot
{
    public readonly IReadOnlyDictionary<string, MachineSnapshot> Machines;

    public readonly IReadOnlyDictionary<string, float> Bound;

    public LogicSnapshot(IReadOnlyDictionary<string, MachineSnapshot> machines, IReadOnlyDictionary<string, float> bound)
    {
        Machines = machines;
        Bound = bound;
    }
}
