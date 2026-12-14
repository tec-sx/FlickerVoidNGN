using FlickerVoid.EngineLegacy.Animation.Graphs;

namespace FlickerVoid.EditorLegacy.Core.Setups.Graphs;

/// <summary>The content's animation assets as the Pose graph view reads them: blend spaces for their axes' pins, skeletons for their masks.</summary>
public interface ISetupAssets : IAnimationAssets
{
    /// <summary>The names of the joint masks the skeleton file defines; none when it can't be read.</summary>
    IReadOnlyList<string> GetMasks(string skeleton);
}
