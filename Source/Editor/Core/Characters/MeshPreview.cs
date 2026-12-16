using Straylight.Framework.Gameplay.Animation.Actors;

namespace Straylight.Editor.Core.Characters;

/// <summary>The level of detail and the skinning the character bar draws the character with; level -1 lets the distance choose.</summary>
public readonly struct MeshPreview
{
    public readonly int Level;

    public readonly SkinMethodType Skin;

    public MeshPreview(int level, SkinMethodType skin)
    {
        Level = level;
        Skin = skin;
    }
}
