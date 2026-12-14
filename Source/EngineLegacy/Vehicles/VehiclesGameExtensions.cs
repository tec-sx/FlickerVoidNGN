using Arch.Core;

using FlickerVoid.EngineLegacy.Creations;
using FlickerVoid.EngineLegacy.Physics;
using FlickerVoid.EngineLegacy.Rendering.Meshes;
using FlickerVoid.EngineLegacy.Runtime.Content;
using FlickerVoid.EngineLegacy.Runtime.Loop;
using FlickerVoid.EngineLegacy.Vehicles.Serialization;

using Microsoft.Extensions.Logging;

namespace FlickerVoid.EngineLegacy.Vehicles;

/// <summary>Adds vehicles to a game.</summary>
public static class VehiclesGameExtensions
{
    /// <summary>
    /// Adds the <c>.fvvehicle</c> file kind and its schema, so the content check reads vehicle files, and the <c>vehicle</c> scene
    /// component, whose parts are spawned from its file through the <see cref="IContentManager"/> service (none without one) and
    /// drawn through a mesh source, after <c>AddRendering</c>, as their look from Blender when one was built (the <see cref="VehicleLooks"/> service). Adding it again does nothing.
    /// </summary>
    public static void AddVehicles(this Game game)
    {
        if (game.Services.GetService<VehicleSpawnSystem>() is not null)
        {
            return;
        }

        ArrayRegistry.Add<StaticBody>();
        ArrayRegistry.Add<RigidBody>();
        game.Schemas.AddFile("vehicle", VehicleFile.Extension, static () => VehiclesJsonContext.Default.VehicleFile);
        game.Spawner.Register("vehicle", VehiclesJsonContext.Default.Vehicle);
        ILogger logger = game.LoggerFactory.CreateLogger(typeof(VehicleFile));
        CreationFiles<VehicleFile> files = new(logger, VehiclesJsonContext.Default.VehicleFile);
        VehicleLooks looks = new(files);
        game.Services.AddService(looks);
        if (game.Services.GetService<MeshSources>() is { } meshes)
        {
            VehicleMeshSource source = new(files, looks);
            meshes.Add(source);
        }

        CreationParts parts = game.AddCreations();
        IContentManager? content = game.Services.GetService<IContentManager>();
        VehicleSpawnSystem spawner = new(game.World, parts, files, looks, content);
        game.FrameSystems.Add(spawner);
        game.Services.AddService(spawner);
        if (content is not null)
        {
            VehicleDriveSystem drive = new(game.World, parts, spawner, files, content, () => game.Services.GetService<IPhysicsSystem>());
            game.FixedSystems.Add(drive);
            game.Services.AddService(drive);
        }
    }
}
