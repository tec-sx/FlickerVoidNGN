using Straylight.Framework.Gameplay.Animation.Clips;

namespace FlickerVoid.Tools.Builder.Formats;

/// <summary>Where a model's normals come from as it is imported.</summary>
public enum ModelNormals
{
    /// <summary>The file's own, made flat where the file has none.</summary>
    Import,

    /// <summary>Each triangle's own facing, so every face shows as a facet.</summary>
    Flat,

    /// <summary>Averaged over the faces that meet at a corner, across edges no sharper than the smoothing angle.</summary>
    Smooth,
}
