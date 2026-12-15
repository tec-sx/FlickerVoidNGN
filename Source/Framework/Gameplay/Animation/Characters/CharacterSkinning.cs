using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.Characters;

/// <summary>How the character's skins blend their joints and the most joints a vertex is moved by.</summary>
public sealed class CharacterSkinning : IAnimationData
{
    public SkinMethodType Method = SkinMethodType.DualQuaternion;

    public int MaxWeights = 8;

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        Method = reader.ReadEnum(data, "method", Method);
        MaxWeights = reader.ReadInt(data, "maxWeights", MaxWeights);
    }
}
