using System;
using Straylight.Engine.Managers.Graphics.Scene;

namespace Straylight.Framework.Presentation.Graphics.Views;

/// <summary>The render scene of each layer in use, made the first time a row or a view asks for its layer.</summary>
internal sealed class LayerScenes
{
    private readonly RenderScene?[] _scenes = new RenderScene?[RenderLayers.Count];

    public RenderScene Get(int layer)
    {
        Check(layer);
        RenderScene? scene = _scenes[layer];
        if (scene is null)
        {
            scene = new RenderScene();
            _scenes[layer] = scene;
        }

        return scene;
    }

    /// <summary>The layer's scene, or null while nothing asked for it.</summary>
    public RenderScene? Find(int layer)
    {
        return _scenes[layer];
    }

    public static void Check(int layer)
    {
        if ((uint)layer >= RenderLayers.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(layer), "A layer is a number from 0 to " + (RenderLayers.Count - 1) + ".");
        }
    }
}
