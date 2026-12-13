using FlickerVoid.EngineLegacy.Animation.BlendSpaces;
using FlickerVoid.EngineLegacy.Animation.Clips;

namespace FlickerVoid.EngineLegacy.Animation.Graphs;

/// <summary>Finds the assets pose graphs play, by their content paths.</summary>
public interface IAnimationAssets
{
    /// <summary>The clip at the path, or null when there is none.</summary>
    Clip? FindClip(string path);

    /// <summary>The blend space at the path, built, or null when there is none.</summary>
    BlendSpace? FindBlendSpace(string path);
}
