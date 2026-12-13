using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Animation.Characters;

/// <summary>A part's mesh at one level of detail: a file made by hand, or the full mesh simplified by the builder.</summary>
public sealed class CharacterLodMesh
{
    /// <summary>A mesh made for this level; empty to simplify the part's own.</summary>
    [ContentFile(".glb", ".gltf")]
    public string File { get; set; } = "";

    /// <summary>The share of the full mesh's triangles the simplified mesh keeps, from 0 to 1.</summary>
    public float Keep { get; set; } = 0.5f;
}
