using Arch.Core;

using FlickerVoid.EngineLegacy.Buildings.Serialization;
using FlickerVoid.EngineLegacy.Cameras.Shots;
using FlickerVoid.EngineLegacy.Cameras.Triggers;
using FlickerVoid.EngineLegacy.Creations;
using FlickerVoid.EngineLegacy.Interaction.Interactables;
using FlickerVoid.EngineLegacy.Interaction.Locks;
using FlickerVoid.EngineLegacy.Interaction.Toggles;
using FlickerVoid.EngineLegacy.Physics;
using FlickerVoid.EngineLegacy.Rendering.Cameras;
using FlickerVoid.EngineLegacy.Rendering.Lighting;
using FlickerVoid.EngineLegacy.Rendering.Meshes;
using FlickerVoid.EngineLegacy.Runtime.Content;
using FlickerVoid.EngineLegacy.Runtime.Loop;

using Microsoft.Extensions.Logging;

namespace FlickerVoid.EngineLegacy.Buildings;

/// <summary>Adds buildings to a game.</summary>
public static class BuildingsGameExtensions
{
    /// <summary>
    /// Adds the <c>.fvbuilding</c> file kind and its schema, so the content check reads building files, and the <c>building</c> scene
    /// component, whose parts are spawned from its file through the <see cref="IContentManager"/> service (none without one) and
    /// drawn through a mesh source, after <c>AddRendering</c>; the system that runs elevators and their call buttons, and the one that
    /// switches to a building's shots as its trigger areas are walked into (with <c>AddCameras</c>). Adding it again does nothing.
    /// </summary>
    public static void AddBuildings(this Game game)
    {
        if (game.Services.GetService<BuildingSpawnSystem>() is not null)
        {
            return;
        }

        ArrayRegistry.Add<StaticBody>();
        ArrayRegistry.Add<RigidBody>();
        ArrayRegistry.Add<Elevator>();
        ArrayRegistry.Add<ElevatorCall>();
        ArrayRegistry.Add<BuildingCue>();
        ArrayRegistry.Add<Lockable>();
        ArrayRegistry.Add<Camera>();
        ArrayRegistry.Add<Shot>();
        ArrayRegistry.Add<PlacedShot>();
        ArrayRegistry.Add<TriggerArea>();
        ArrayRegistry.Add<UsePoint>();
        ArrayRegistry.Add<UseSweep>();
        ArrayRegistry.Add<Toggle>();
        ArrayRegistry.Add<IndoorVolume>();
        game.Schemas.AddFile("building", BuildingFile.Extension, static () => BuildingsJsonContext.Default.BuildingFile);
        game.Spawner.Register("building", BuildingsJsonContext.Default.Building);
        ILogger logger = game.LoggerFactory.CreateLogger(typeof(BuildingFile));
        CreationFiles<BuildingFile> files = new(logger, BuildingsJsonContext.Default.BuildingFile);
        if (game.Services.GetService<MeshSources>() is { } meshes)
        {
            BuildingMeshSource source = new(files);
            meshes.Add(source);
        }

        CreationParts parts = game.AddCreations();
        IContentManager? content = game.Services.GetService<IContentManager>();
        BuildingSpawnSystem spawner = new(game.World, parts, files, content);
        game.FrameSystems.Add(spawner);
        game.Services.AddService(spawner);
        ElevatorSystem elevators = new(game.World, game.Events, parts);
        game.Services.AddService(elevators);
        BuildingCueSystem cues = new(game.World, game.Events, game.Services, parts);
        game.Services.AddService(cues);
    }
}
