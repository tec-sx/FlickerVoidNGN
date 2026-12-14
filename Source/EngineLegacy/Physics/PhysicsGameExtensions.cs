using System.Numerics;

using Arch.Core;

using FlickerVoid.EngineLegacy.Physics.Colliders;
using FlickerVoid.EngineLegacy.Runtime.Entities;
using FlickerVoid.EngineLegacy.Runtime.Geometry;
using FlickerVoid.EngineLegacy.Runtime.Greyboxes;
using FlickerVoid.EngineLegacy.Runtime.Loop;
using FlickerVoid.EngineLegacy.Runtime.Solids;

namespace FlickerVoid.EngineLegacy.Physics;

/// <summary>Adds physics to a game.</summary>
public static class PhysicsGameExtensions
{
    /// <summary>Runs a <see cref="PhysicsSystem"/> in the game's fixed steps, registers it as a service (also as the <see cref="IGroundProbe"/> characters' feet find the ground with), lets scene files add "rigidBody", "staticBody" and "wheeledBody" components, gives solid greyboxes static boxes while playing, and draws moving bodies between their steps.</summary>
    public static IPhysicsSystem AddPhysics(this Game game)
    {
        PhysicsSystem physics = new(game.World);
        game.FixedSystems.Add(physics);
        game.Services.AddService<IPhysicsSystem>(physics);
        game.Services.AddService<IGroundProbe>(physics);
        game.Spawner.Register("rigidBody", PhysicsJsonContext.Default.RigidBody);
        game.Spawner.Register("staticBody", PhysicsJsonContext.Default.StaticBody);
        game.Spawner.Register("wheeledBody", PhysicsJsonContext.Default.WheeledBody);
        World world = game.World;
        game.Lifecycle.OnActivate((Entity entity, ref Greybox greybox) => AddGreyboxBody(world, entity, greybox));
        game.Lifecycle.OnActivate((Entity entity, ref RigidBody _) => MotionSmoothing.Smooth(world, entity));
        game.Lifecycle.OnActivate((Entity entity, ref WheeledBody _) => MotionSmoothing.Smooth(world, entity));
        return physics;
    }

    /// <summary>Gives a solid greybox without a body of its own a static box of its size, standing on the entity as the box does, or the triangles of the shape it was given.</summary>
    private static void AddGreyboxBody(World world, Entity entity, Greybox greybox)
    {
        if (!greybox.Solid || world.Has<StaticBody>(entity) || world.Has<RigidBody>(entity))
        {
            return;
        }

        if (greybox.Mesh is { } shape)
        {
            SolidTriangles triangles = shape.Triangulate();
            Vector3[] positions = [.. triangles.Vertices.Select(static vertex => vertex.Position)];
            int[] indices = [.. triangles.Indices.Select(static index => (int)index)];
            TriangleCollider shaped = new() { Positions = positions, Indices = indices };
            world.Add(entity, new StaticBody { Collider = shaped });
            return;
        }

        Vector3 offset = new(0, greybox.Size.Y / 2, 0);
        BoxCollider collider = new() { Size = greybox.Size, Offset = offset };
        StaticBody body = new() { Collider = collider };
        world.Add(entity, body);
    }
}
