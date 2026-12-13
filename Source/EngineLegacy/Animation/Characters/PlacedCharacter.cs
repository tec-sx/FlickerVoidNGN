using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Animation.Characters;

/// <summary>A character placed in a level: the file it is made from, whose body the entity draws playing the body's own takes.</summary>
public struct PlacedCharacter
{
    [ContentFile(CharacterFile.Extension)]
    public required string File { get; set; }
}
