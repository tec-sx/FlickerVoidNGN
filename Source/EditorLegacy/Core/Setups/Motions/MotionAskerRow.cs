namespace FlickerVoid.EditorLegacy.Core.Setups.Motions;

/// <summary>What asks for a motion: a state of the setup's machines, or a code file naming it, with its kind (state, C#).</summary>
public sealed record MotionAskerRow(string Name, string Kind);
