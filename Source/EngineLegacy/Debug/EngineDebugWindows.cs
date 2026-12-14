using Arch.Core;

using FlickerVoid.EngineLegacy.Animation.Frames;
using FlickerVoid.EngineLegacy.Graphics.Devices;
using FlickerVoid.EngineLegacy.Interaction.Interactors;
using FlickerVoid.EngineLegacy.Rendering;
using FlickerVoid.EngineLegacy.Rendering.Pipeline;
using FlickerVoid.EngineLegacy.Runtime.Loop;

namespace FlickerVoid.EngineLegacy.Debug;

/// <summary>Adds the engine's own debug windows to a <see cref="DebugUi"/>.</summary>
public static class EngineDebugWindows
{
    /// <summary>Adds Stats (frame rate, CPU, memory, GPU), Console and Facts (the game's and the app's) to the Engine menu.</summary>
    public static void AddEngineWindows(this DebugUi ui, Game game, IGraphicsDevice device)
    {
        StatsWindow stats = new(ui, device, game.World, game.Times) { IsOpen = true };
        ConsoleWindow console = new(game.DebugConsole);
        FactsWindow facts = new(game.Facts);
        ui.Windows.Add(stats);
        ui.Windows.Add(console);
        ui.Windows.Add(facts);
    }

    /// <summary>
    /// Adds Rendering (features, through the game's <see cref="RenderingSettings"/> when given, and lighting mood), Profiler (time
    /// per render pass) and Lights to the Rendering menu.
    /// </summary>
    public static void AddRenderingWindows(this DebugUi ui, SceneRenderer renderer, World world, RenderingSettings? settings = null)
    {
        RenderingWindow rendering = new(renderer, settings);
        ProfilerWindow profiler = new(renderer);
        LightsWindow lights = new(world);
        ui.Windows.Add(rendering);
        ui.Windows.Add(profiler);
        ui.Windows.Add(lights);
    }

    /// <summary>
    /// Adds Animation (the animation system's time a frame by phase, the characters it posed and how the renderer drew them, and
    /// the bytes of their skins) to the Engine menu and returns it; null when the game has no animation.
    /// </summary>
    public static AnimationWindow? AddAnimationWindow(this DebugUi ui, Game game, SceneRenderer renderer)
    {
        if (game.Services.GetService<AnimationSystem>() is not { } animation)
        {
            return null;
        }

        AnimationWindow window = new(animation, renderer);
        ui.Windows.Add(window);
        return window;
    }

    /// <summary>
    /// Adds Interaction (the watched interactor's candidates, occlusion, offers and last input, and its trace drawn over the game) to
    /// the Engine menu and returns it; null when the game has no interaction.
    /// </summary>
    public static InteractionWindow? AddInteractionWindow(this DebugUi ui, Game game)
    {
        if (game.Services.GetService<InteractionSystem>() is not { } interaction)
        {
            return null;
        }

        InteractionWindow window = new(game.World, interaction);
        ui.Windows.Add(window);
        return window;
    }
}
