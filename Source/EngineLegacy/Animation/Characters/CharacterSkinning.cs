using FlickerVoid.EngineLegacy.Rendering.Meshes;

namespace FlickerVoid.EngineLegacy.Animation.Characters;

/// <summary>How the character's skins blend their joints and the most joints a vertex is moved by.</summary>
public sealed class CharacterSkinning
{
    public SkinMethod Method { get; set; } = SkinMethod.DualQuaternion;

    public int MaxWeights { get; set; } = 8;
}
