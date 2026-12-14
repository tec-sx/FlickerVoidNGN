
using Arch.Core;

using FlickerVoid.EngineLegacy.Rendering.Extraction;
using FlickerVoid.EngineLegacy.Rendering.Instancing;
using FlickerVoid.EngineLegacy.Rendering.Lighting;
using FlickerVoid.EngineLegacy.Rendering.Materials;
using FlickerVoid.EngineLegacy.Rendering.Meshes;
using FlickerVoid.EngineLegacy.Rendering.Moods;
using FlickerVoid.EngineLegacy.Rendering.Outlines;
using FlickerVoid.EngineLegacy.Rendering.Pipeline;
using FlickerVoid.EngineLegacy.Rendering.PostProcessing;
using FlickerVoid.EngineLegacy.Rendering.Serialization;
using FlickerVoid.EngineLegacy.Runtime.Content;
using FlickerVoid.EngineLegacy.Runtime.Loop;

using Microsoft.Extensions.Logging;

namespace FlickerVoid.EngineLegacy.Rendering;

/// <summary>Adds rendering to a game.</summary>
public static class RenderingGameExtensions
{
    /// <summary>Lets scene files add "camera", "meshRenderer", "pointLight", "spotLight", "irradianceVolume", "sceneMood", "sceneEnvironment", "outline", "mainCamera", "indoorVolume", "fogVolume", "uncut", "instancedSkin" and "doorway" components, which a <see cref="SceneRenderer"/> draws, the <see cref="MeshSources"/> service, the <see cref="SceneRendererSetup"/> service (which gives renderers those sources), the <see cref="RenderingSettings"/> service with its console variables, and the mood, environment, lens, material, canvas, flare and texture settings file kinds with their schemas.</summary>
    public static void AddRendering(this Game game)
    {
        game.Spawner.Register("camera", RenderingJsonContext.Default.Camera);
        game.Spawner.Register("meshRenderer", RenderingJsonContext.Default.MeshRenderer);
        game.Spawner.Register("pointLight", RenderingJsonContext.Default.PointLight);
        game.Spawner.Register("spotLight", RenderingJsonContext.Default.SpotLight);
        game.Spawner.Register("irradianceVolume", RenderingJsonContext.Default.IrradianceVolume);
        game.Spawner.Register("sceneMood", RenderingJsonContext.Default.SceneMood);
        game.Spawner.Register("sceneEnvironment", RenderingJsonContext.Default.SceneEnvironment);
        game.Spawner.Register("outline", RenderingJsonContext.Default.Outline);
        game.Spawner.Register("mainCamera", RenderingJsonContext.Default.MainCamera);
        game.Spawner.Register("indoorVolume", RenderingJsonContext.Default.IndoorVolume);
        game.Spawner.Register("fogVolume", RenderingJsonContext.Default.FogVolume);
        game.Spawner.Register("uncut", RenderingJsonContext.Default.Uncut);
        game.Spawner.Register("instancedSkin", RenderingJsonContext.Default.InstancedSkin);
        game.Spawner.Register("doorway", RenderingJsonContext.Default.Doorway);
        game.Schemas.AddFile("mood", LightingMood.Extension, static () => RenderingJsonContext.Default.LightingMood);
        game.Schemas.AddFile("environment", LightingEnvironment.Extension, static () => RenderingJsonContext.Default.LightingEnvironment);
        game.Schemas.AddFile("lens", CameraLens.Extension, static () => RenderingJsonContext.Default.CameraLens, CameraLens.CreateSchema);
        game.Schemas.AddFile("material", MaterialFile.Extension, static () => RenderingJsonContext.Default.MaterialFile);
        game.Schemas.AddFile("master", MasterFile.Extension, static () => RenderingJsonContext.Default.MasterFile);
        game.Schemas.AddFile("canvas", CanvasFile.Extension, static () => RenderingJsonContext.Default.CanvasFile);
        game.Schemas.AddFile("flare", FlareFile.Extension, static () => RenderingJsonContext.Default.FlareFile);
        game.Schemas.AddFile("texture", TextureSettings.Extension, static () => RenderingJsonContext.Default.TextureSettings);
        game.Schemas.AddFile("import", ModelImportSettings.Extension, static () => RenderingJsonContext.Default.ModelImportSettings);
        MeshSources meshes = new();
        game.Services.AddService(meshes);
        SceneRendererSetup setup = new();
        setup.Add(renderer => renderer.Meshes = meshes);
        game.Services.AddService(setup);
        RenderingSettings settings = new();
        settings.Register(game.DebugConsole);
        game.Services.AddService(settings);
        ArrayRegistry.Add<Hidden>();
        ArrayRegistry.Add<ShadowOnly>();
        ArrayRegistry.Add<Greyed>();
        ArrayRegistry.Add<MeshPreview>();
        ArrayRegistry.Add<Undrawn>();
        ArrayRegistry.Add<Cutaway>();
        ArrayRegistry.Add<RequestedOutlines>();
        ArrayRegistry.Add<InstancedMesh>();
    }

    /// <summary>
    /// Adds the mood system (a frame system and service), which keeps the mood on screen from the scene's environment and
    /// mood and the story's rules over the content given, for whatever draws the game to take each frame; after <see cref="AddRendering"/>.
    /// </summary>
    public static MoodSystem AddMoods(this Game game, IContentManager content)
    {
        ILogger<MoodSystem> logger = game.LoggerFactory.CreateLogger<MoodSystem>();
        MoodSystem moods = new(game, content, logger);
        game.FrameSystems.Add(moods);
        game.Services.AddService(moods);
        return moods;
    }
}
