using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.Characters;

/// <summary>A part's mesh at one level of detail: a file made by hand, or the full mesh simplified by the builder.</summary>
public sealed class CharacterLodMesh : IAnimationData
{
    /// <summary>A mesh made for this level; empty to simplify the part's own.</summary>
    public string File = "";

    /// <summary>The share of the full mesh's triangles the simplified mesh keeps, from 0 to 1.</summary>
    public float Keep = 0.5f;

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        File = reader.ReadString(data, "file", File);
        Keep = reader.ReadFloat(data, "keep", Keep);
    }
}
