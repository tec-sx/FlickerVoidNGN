using Straylight.Extensions.Gameplay.Character.Feet;
using Straylight.Extensions.Gameplay.Character.Styles;

namespace Straylight.Extensions.Gameplay.Character;

/// <summary>
/// What the Character extension found on a body from its part of a character file, shared by every animator of the file on that
/// body: the feet, and how it walks when no tag it holds asks for another style.
/// </summary>
public sealed class CharacterRigging
{
    public CharacterRigging(RigFeet? feet, LocomotionStyle style)
    {
        Feet = feet;
        Style = style;
    }

    /// <summary>The legs that stand on the ground; null when the file names none or the body lacks them.</summary>
    public readonly RigFeet? Feet;

    public readonly LocomotionStyle Style;
}
