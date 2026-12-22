using System.Text.Json;
using Straylight.Extensions.Gameplay.Character.Feet;
using Straylight.Extensions.Gameplay.Character.Styles;
using Straylight.Framework.Gameplay.Animation;

namespace Straylight.Extensions.Gameplay.Character;

/// <summary>
/// The Character extension's part of a character file: its top-level <c>feet</c> (the legs that stand on the ground) and
/// <c>style</c> (how it walks) blocks; read only when the file has one of them.
/// </summary>
public sealed class CharacterBlocks : IAnimationData
{
    /// <summary>The legs standing on the ground; null when the file stands no feet.</summary>
    public CharacterFeet? Feet;

    /// <summary>How the character walks, which a setup's locomotion style node lays over its clips; none walks as animated.</summary>
    public StyleChoice? Style;

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        Feet = reader.ReadOptionalObject(data, "feet", Feet);
        Style = reader.ReadOptionalObject(data, "style", Style);
    }
}
