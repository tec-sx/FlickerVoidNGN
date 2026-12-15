using Straylight.Framework.Gameplay.Animation.BlendSpaces;
using Straylight.Framework.Gameplay.Animation.Clips;

namespace Straylight.Framework.Gameplay.Animation.Graphs;

/// <summary>Finds the assets pose graphs play, by their content paths.</summary>
public interface IAnimationAssets
{
    /// <summary>The clip at the path, or null when there is none.</summary>
    Clip? FindClip(string path);

    /// <summary>The blend space at the path, built, or null when there is none.</summary>
    BlendSpace? FindBlendSpace(string path);
}
