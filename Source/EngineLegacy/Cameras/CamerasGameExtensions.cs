using Arch.Core;

using FlickerVoid.EngineLegacy.Cameras.Cutaways;
using FlickerVoid.EngineLegacy.Cameras.Directing;
using FlickerVoid.EngineLegacy.Cameras.Layers;
using FlickerVoid.EngineLegacy.Cameras.Scripting;
using FlickerVoid.EngineLegacy.Cameras.Serialization;
using FlickerVoid.EngineLegacy.Cameras.Shots;
using FlickerVoid.EngineLegacy.Cameras.Transitions;
using FlickerVoid.EngineLegacy.Cameras.Triggers;
using FlickerVoid.EngineLegacy.Flow.Graphs;
using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Rendering;
using FlickerVoid.EngineLegacy.Rendering.Outlines;
using FlickerVoid.EngineLegacy.Rendering.Pipeline;
using FlickerVoid.EngineLegacy.Runtime.Loop;

namespace FlickerVoid.EngineLegacy.Cameras;

/// <summary>
/// Adds directed cameras to a game: the <c>shot</c>, <c>cameraTarget</c>, <c>triggerArea</c>, <c>triggerActivator</c> and
/// <c>cameraCue</c> components, the trigger area system (fixed) and cue system, the <c>cutToShot</c>, <c>playShot</c> and
/// <c>shakeCamera</c> effects, the <c>switchShot</c>, <c>playShot</c>, <c>waitForShotMarker</c>, <c>fade</c> and
/// <c>shakeCamera</c> flow nodes, the <c>cameraRig</c> data asset type and its layers (<c>follow</c>, <c>look</c>, <c>shake</c>, <c>zoomPunch</c>), the camera director (a frame system and service), the shot mood system (a frame system laying the live shot's mood), the cutaway system (a frame system and service) and, in every scene renderer the host creates, the transition pass; after <c>AddRendering</c>.
/// </summary>
public static class CamerasGameExtensions
{
    public static CameraDirector AddCameras(this Game game)
    {
        game.Spawner.Register("shot", CamerasJsonContext.Default.Shot);
        ArrayRegistry.Add<PlacedShot>();
        game.Spawner.Register("cameraTarget", CamerasJsonContext.Default.CameraTarget);
        game.Data.AddResolver(CamerasJsonContext.Default);
        game.Data.Register<CameraRig>("cameraRig");
        game.Data.RegisterDerived<CameraLayer, FollowLayer>("follow");
        game.Data.RegisterDerived<CameraLayer, LookLayer>("look");
        game.Data.RegisterDerived<CameraLayer, ShakeLayer>("shake");
        game.Data.RegisterDerived<CameraLayer, ZoomPunchLayer>("zoomPunch");
        game.Data.RegisterDerived<Effect, CutToShotEffect>("cutToShot");
        game.Data.RegisterDerived<Effect, PlayShotEffect>("playShot");
        game.Data.RegisterDerived<Effect, ShakeCameraEffect>("shakeCamera");
        game.Data.RegisterDerived<FlowNode, SwitchShotNode>("switchShot");
        game.Data.RegisterDerived<FlowNode, PlayShotNode>("playShot");
        game.Data.RegisterDerived<FlowNode, WaitForShotMarkerNode>("waitForShotMarker");
        game.Data.RegisterDerived<FlowNode, FadeNode>("fade");
        game.Data.RegisterDerived<FlowNode, ShakeCameraNode>("shakeCamera");
        game.Spawner.Register("triggerArea", CamerasJsonContext.Default.TriggerArea);
        game.Spawner.Register("triggerActivator", CamerasJsonContext.Default.TriggerActivator);
        game.Spawner.Register("cameraCue", CamerasJsonContext.Default.CameraCue);
        TriggerAreaSystem triggers = new(game.World, game.Events, game.Services);
        game.FixedSystems.Add(triggers);
        game.Services.AddService(triggers);
        CameraDirector director = new(game);
        game.FrameSystems.Add(director);
        game.Services.AddService(director);
        ShotMoodSystem shotMoods = new(game, director);
        game.FrameSystems.Add(shotMoods);
        CameraCueSystem cues = new(game, director);
        game.Services.AddService(cues);
        CutawaySystem cutaways = new(game.World, director);
        game.FrameSystems.Add(cutaways);
        game.Services.AddService(cutaways);
        SceneRendererSetup? renderers = game.Services.GetService<SceneRendererSetup>();
        renderers?.Add(AddTransitionPass);
        return director;
    }

    /// <summary>Lays transitions over the frame after the outlines, so they fade too.</summary>
    private static void AddTransitionPass(SceneRenderer renderer)
    {
        TransitionPass pass = new(renderer);
        OutlinePass? outlines = renderer.Pipeline.Find<OutlinePass>();
        if (outlines is null)
        {
            renderer.Pipeline.Add(pass);
        }
        else
        {
            renderer.Pipeline.InsertAfter(outlines, pass);
        }
    }
}
