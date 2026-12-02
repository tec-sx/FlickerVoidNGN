using FlickerVoid.Engine.Animation.Clips;
using FlickerVoid.Engine.Animation.Frames;
using FlickerVoid.Engine.Animation.Serialization;
using FlickerVoid.Engine.Animation.Skeletons;
using FlickerVoid.Engine.Rendering.Meshes;
using FlickerVoid.Engine.Rendering.Pipeline;
using FlickerVoid.Engine.Runtime.Content;
using FlickerVoid.Engine.Runtime.Loop;

namespace FlickerVoid.Engine.Animation;

/// <summary>Adds animation to a game.</summary>
public static class AnimationGameExtensions
{
    /// <summary>
    /// Adds the <c>meshAnimator</c> component, the skeleton and clip file kinds with their schemas, the frame's <see cref="SkinPalette"/> (a
    /// service the game's renderers are set up with, after <c>AddRendering</c>) and the <see cref="AnimationSystem"/> (a frame
    /// system and service) that fills it, finding rigs through the <see cref="IContentManager"/> service once there is one.
    /// Adding it again does nothing.
    /// </summary>
    public static AnimationSystem AddAnimation(this Game game)
    {
        if (game.Services.GetService<AnimationSystem>() is { } added)
        {
            return added;
        }

        game.Spawner.Register("meshAnimator", AnimationJsonContext.Default.MeshAnimator);
        game.Schemas.AddFile("skeleton", SkeletonFile.Extension, static () => AnimationJsonContext.Default.SkeletonFile);
        game.Schemas.AddFile("clip", ClipFile.Extension, static () => AnimationJsonContext.Default.ClipFile);
        SkinPalette palette = new();
        game.Services.AddService(palette);
        AnimationSystem animation = new(game.World, palette, () => game.Services.GetService<IContentManager>(), () => game.Jobs);
        game.FrameSystems.Add(animation);
        game.Services.AddService(animation);
        game.Services.GetService<SceneRendererSetup>()?.Add(renderer => renderer.Skins = palette);
        return animation;
    }
}
