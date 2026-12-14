namespace FlickerVoid.EditorLegacy.Core.Setups.Motions;

/// <summary>An entry that could play the selected entry's motion: how many tags it is for, or which it needs, and whether it wins.</summary>
public sealed record MotionCandidateRow(string Name, string Note, bool IsWinner, bool IsCandidate);
