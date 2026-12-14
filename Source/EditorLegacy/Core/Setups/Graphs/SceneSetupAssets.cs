using FlickerVoid.EditorLegacy.Core.Scenes;
using FlickerVoid.EngineLegacy.Animation.BlendSpaces;
using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Frames;
using FlickerVoid.EngineLegacy.Animation.Skeletons;

namespace FlickerVoid.EditorLegacy.Core.Setups.Graphs;

/// <summary>The editor's level's animation library as the Pose graph view's assets.</summary>
public sealed class SceneSetupAssets(EditorScene scene) : ISetupAssets
{
    private EngineLegacy.Animation.Animators.AnimationLibrary? Library => scene.Game.Services.GetService<AnimationSystem>()?.Library;

    public Clip? FindClip(string path) => Library?.FindClip(path);

    public BlendSpace? FindBlendSpace(string path) => Library?.FindBlendSpace(path);

    public IReadOnlyList<string> GetMasks(string skeleton)
    {
        if (skeleton.Length == 0 || Library?.FindSkeleton(skeleton) is not { } found)
        {
            return [];
        }

        return [.. found.Masks.Keys.Order(StringComparer.Ordinal)];
    }
}
