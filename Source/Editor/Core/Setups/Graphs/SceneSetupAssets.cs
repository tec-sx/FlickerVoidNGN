using Straylight.Editor.Core.Scenes;
using Straylight.Framework.Gameplay.Animation.Animators;
using Straylight.Framework.Gameplay.Animation.BlendSpaces;
using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Editor.Core.Setups.Graphs;

/// <summary>The edited game's animation library as the Pose graph view's assets.</summary>
public sealed class SceneSetupAssets : ISetupAssets
{
    private readonly EditorScene _scene;

    public SceneSetupAssets(EditorScene scene)
    {
        _scene = scene;
    }

    private AnimationLibrary Library
    {
        get
        {
            return _scene.Game.Animation.Library;
        }
    }

    public Clip? FindClip(string path)
    {
        return Library.FindClip(path);
    }

    public BlendSpace? FindBlendSpace(string path)
    {
        return Library.FindBlendSpace(path);
    }

    public IReadOnlyList<string> GetMasks(string skeleton)
    {
        if (skeleton.Length == 0)
        {
            return [];
        }

        Skeleton? found = Library.FindSkeleton(skeleton);
        if (found is null)
        {
            return [];
        }

        List<string> names = new List<string>(found.Masks.Keys);
        names.Sort(StringComparer.Ordinal);
        return names;
    }
}
