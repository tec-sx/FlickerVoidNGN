namespace FlickerVoid.EditorLegacy.Assets.Characters;

/// <summary>A named entry of a Character tab list, such as a limb: its name, what it holds, and a note at the end.</summary>
public sealed record CharacterIkRow(string Name, string Detail, string Note);
