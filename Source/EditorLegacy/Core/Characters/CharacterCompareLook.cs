namespace FlickerVoid.EditorLegacy.Core.Characters;

/// <summary>How the compare draws the right side: its joints tinted by error, the left's skeleton as a ghost, errors drawn larger, and the tolerance in metres.</summary>
public readonly record struct CharacterCompareLook(bool Heat, bool Ghost, int Exaggerate, float Allowed);
