using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Foliage.Plants;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics;
using Straylight.Framework.Physics.Bodies;
using Straylight.Framework.Physics.Shapes;

namespace Straylight.Extensions.Foliage.Placing;

/// <summary>What the plants are to whoever walks into them: a cell's trunks as one body that stands, and each felled one as a body that falls and lies.</summary>
internal sealed class FoliageBodies
{
    // Wood's density, and how much of a capsule of the trunk's foot a trunk that thins out weighs.
    private const float Density = 600;
    private const float Thinning = 0.45f;

    private readonly Game _game;
    private readonly Dictionary<ulong, Entity> _trunks = new Dictionary<ulong, Entity>();
    private ShapeHandle[] _shapes = new ShapeHandle[16];
    private Transform[] _places = new Transform[16];

    public FoliageBodies(Game game)
    {
        _game = game;
    }

    /// <summary>The trunks that lie, by the names of the plants they were.</summary>
    public Dictionary<ulong, Entity> Trunks
    {
        get
        {
            return _trunks;
        }
    }

    /// <summary>Makes the cell's body anew from the plants that stand and block, and from the stumps.</summary>
    public void Write(FoliageCell cell)
    {
        Remove(cell);
        PhysicsManager physics = _game.Physics;
        int count = 0;
        for (int i = 0; i < cell.Count; i++)
        {
            ref StandingPlant plant = ref cell.Plants[i];
            PlantFile file = plant.Plant.File;
            if (!file.Blocks || plant.State == PlantStateType.Cleared)
            {
                continue;
            }

            float radius = file.Orders[0].Radius * plant.Scale;
            float height = file.Height * file.Orders[0].Length * plant.Scale;
            if (plant.State == PlantStateType.Felled)
            {
                height = file.Stump * plant.Scale;
                if (height <= 0)
                {
                    continue;
                }
            }

            if (count == _shapes.Length)
            {
                Array.Resize(ref _shapes, count * 2);
                Array.Resize(ref _places, count * 2);
            }

            // The capsule's round foot stands in the ground.
            _shapes[count] = physics.Shapes.AddCapsule(radius, height + radius);
            Vector3 middle = plant.Position + new Vector3(0, (height - radius) / 2, 0);
            _places[count] = Transform.Identity;
            _places[count].Position = middle;
            count++;
        }

        if (count == 0)
        {
            return;
        }

        ReadOnlySpan<ShapeHandle> shapes = new ReadOnlySpan<ShapeHandle>(_shapes, 0, count);
        ReadOnlySpan<Transform> places = new ReadOnlySpan<Transform>(_places, 0, count);
        cell.Shape = physics.Shapes.AddCompound(shapes, places);
        for (int i = 0; i < count; i++)
        {
            physics.Shapes.Release(_shapes[i]);
        }

        cell.Body = _game.Entities.Create();
        Transform origin = Transform.Identity;
        _game.Transforms.Add(cell.Body, in origin, Entity.None);
        BodyDescription description = BodyDescription.Of(BodyKindType.Static, cell.Shape);
        description.IsOwned = true;
        physics.AddBody(cell.Body, in description);
    }

    public void Remove(FoliageCell cell)
    {
        if (cell.Body.IsNone)
        {
            return;
        }

        if (_game.Entities.IsAlive(cell.Body))
        {
            _game.Physics.RemoveBody(cell.Body);
            _game.Entities.Destroy(cell.Body);
        }

        _game.Physics.Shapes.Release(cell.Shape);
        cell.Body = Entity.None;
    }

    /// <summary>A felled plant's trunk and crown as a body above its stump, already leaning the way it falls.</summary>
    public Entity Drop(in StandingPlant plant, Vector3 direction)
    {
        PlantFile file = plant.Plant.File;
        Vector3 axis = Vector3.Cross(Vector3.UnitY, direction);
        Quaternion turned = Quaternion.CreateFromAxisAngle(Vector3.UnitY, plant.Turn);
        Quaternion leaning = Quaternion.CreateFromAxisAngle(axis, 0.06f) * turned;
        Vector3 foot = plant.Position + new Vector3(0, file.Stump * plant.Scale * 0.6f, 0);
        Entity trunk = Lay(plant.Id, plant.Plant, plant.Variant, plant.Scale, foot, leaning);

        // Pushed as if the top were falling already.
        _game.Physics.SetAngularVelocity(trunk, axis * 0.35f);
        return trunk;
    }

    /// <summary>A trunk where it lies, made for a plant just felled or for one a save tells of.</summary>
    public Entity Lay(PlantId id, Plant plant, int variant, float scale, Vector3 position, Quaternion rotation)
    {
        TakeTrunk(id);
        PlantFile file = plant.File;
        PhysicsManager physics = _game.Physics;
        float radius = file.Orders[0].Radius * scale * 0.8f;
        float height = MathF.Max(file.Height * file.Orders[0].Length * scale, radius * 2.5f);
        ShapeHandle capsule = physics.Shapes.AddCapsule(radius, height);
        ReadOnlySpan<ShapeHandle> shapes = new ReadOnlySpan<ShapeHandle>(in capsule);
        Transform middle = Transform.Identity;
        middle.Position.Y = height / 2;
        ReadOnlySpan<Transform> places = new ReadOnlySpan<Transform>(in middle);
        ShapeHandle shape = physics.Shapes.AddCompound(shapes, places);
        physics.Shapes.Release(capsule);
        Entity trunk = _game.Entities.Create();
        Transform place = new Transform();
        place.Position = position;
        place.Rotation = rotation;
        place.Scale = new Vector3(scale);
        _game.Transforms.Add(trunk, in place, Entity.None);
        BodyDescription description = BodyDescription.Of(BodyKindType.Dynamic, shape);
        description.Mass = MathF.PI * radius * radius * height * Density * Thinning;
        description.AngularDamping = 0.3f;
        description.IsOwned = true;
        physics.AddBody(trunk, in description);
        physics.Shapes.Release(shape);
        if (_game.Graphics is not null)
        {
            _game.Graphics.Meshes.Add(trunk, plant.Meshes[variant], plant.Materials[variant], MeshFlags.None);
        }

        _trunks[id.Value] = trunk;
        return trunk;
    }

    public void TakeTrunk(PlantId id)
    {
        Entity trunk;
        if (_trunks.Remove(id.Value, out trunk) && _game.Entities.IsAlive(trunk))
        {
            _game.Entities.Destroy(trunk);
        }
    }

    public void TakeTrunks()
    {
        foreach (KeyValuePair<ulong, Entity> trunk in _trunks)
        {
            if (_game.Entities.IsAlive(trunk.Value))
            {
                _game.Entities.Destroy(trunk.Value);
            }
        }

        _trunks.Clear();
    }
}
