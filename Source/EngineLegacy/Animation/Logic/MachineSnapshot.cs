namespace FlickerVoid.EngineLegacy.Animation.Logic;

/// <summary>A machine's play as plain data, by names, which a save keeps and a load gives back.</summary>
public sealed record MachineSnapshot(string State, float Time, float[] Held, string Entry, string Playing, bool InTransition);
