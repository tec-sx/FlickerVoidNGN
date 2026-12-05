namespace FlickerVoid.Editor.Core.Setups.Live;

/// <summary>
/// A machine of a live character in one frame: the state it is in, the variation or file it plays, how long it has been in the
/// state, whether it is still blending in, and the state it left last.
/// </summary>
public sealed record LiveMachine(string Name, string State, string Playing, float StateTime, bool InTransition, string Left = "");
