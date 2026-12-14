namespace FlickerVoid.EngineLegacy.Animation.Logic;

/// <summary>A character's logic as plain data: each machine's play, by the machine's name, and each bound parameter's smoothed value.</summary>
public sealed record LogicSnapshot(IReadOnlyDictionary<string, MachineSnapshot> Machines, IReadOnlyDictionary<string, float> Bound);
