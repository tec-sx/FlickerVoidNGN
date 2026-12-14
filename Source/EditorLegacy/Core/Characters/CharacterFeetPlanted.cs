namespace FlickerVoid.EditorLegacy.Core.Characters;

/// <summary>Which of a character's feet stand planted at the time the viewport shows, as its clip's footsteps measure them.</summary>
public readonly record struct CharacterFeetPlanted(bool Left, bool Right);
