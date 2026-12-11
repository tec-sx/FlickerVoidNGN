using FlickerVoid.Editor.Core.Scenes;
using FlickerVoid.Engine.Animation.BlendSpaces;
using FlickerVoid.Engine.Animation.Clips;
using FlickerVoid.Engine.Animation.Frames;
using FlickerVoid.Engine.Animation.Skeletons;

namespace FlickerVoid.Editor.Core.Setups.Graphs;

/// <summary>The editor's level's animation library as the Pose graph view's assets.</summary>
public sealed class SceneSetupAssets(EditorScene scene) : ISetupAssets
{
    private Engine.Animation.Animators.AnimationLibrary? Library => scene.Game.Services.GetService<AnimationSystem>()?.Library;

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
