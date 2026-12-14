using System.Numerics;

namespace FlickerVoid.EditorLegacy.Core.Characters;

/// <summary>A name the viewport shows over a character, at a point in the world, with a fainter note after it.</summary>
public readonly record struct CharacterLabel(Vector3 Point, string Text, CharacterLabelKind Kind, string Note = "");
