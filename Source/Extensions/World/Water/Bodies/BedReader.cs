using System;
using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Terrain;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics;
using Straylight.Framework.Physics.Layers;

namespace Straylight.Extensions.Water.Bodies;

/// <summary>
/// Finds the bed under water: the Terrain's ground where there is one, and whatever still bodies stand on it or in its place, such as
/// rocks, a quay or a greybox floor, by rays down from just over the surface.
/// </summary>
internal sealed class BedReader
{
    private const int MostBodies = 1024;

    // A ray starts this far over the surface, so a bridge over it is no bed, and looks this far down.
    private const float Over = 0.5f;
    private const float Down = 80;

    private readonly Game _game;
    private readonly TerrainExtension? _terrain;
    private readonly Entity[] _found = new Entity[MostBodies];
    private readonly Bounds[] _boxes = new Bounds[MostBodies];

    public BedReader(Game game, TerrainExtension? terrain)
    {
        _game = game;
        _terrain = terrain;
    }

    /// <summary>The bed's height at each place of the surface; NaN where there is none. They all lie in the box.</summary>
    public void Read(in Bounds box, ReadOnlySpan<Vector3> places, Span<float> heights)
    {
        TerrainTable? ground = null;
        if (_terrain is not null && _terrain.Table.HasGround)
        {
            ground = _terrain.Table;
        }

        int bodies = Gather(in box, ground);
        PhysicsManager physics = _game.Physics;
        LayerMask still = LayerMask.Of(PhysicsLayerType.Static);
        for (int i = 0; i < places.Length; i++)
        {
            Vector3 place = places[i];
            float height = float.NaN;
            float found;
            if (ground is not null && ground.TryGetHeight(place.X, place.Z, out found))
            {
                height = found;
            }

            for (int body = 0; body < bodies; body++)
            {
                ref Bounds over = ref _boxes[body];
                if (place.X < over.Min.X || place.X > over.Max.X || place.Z < over.Min.Z || place.Z > over.Max.Z)
                {
                    continue;
                }

                Vector3 from = new Vector3(place.X, place.Y + Over, place.Z);
                Ray ray = new Ray(from, -Vector3.UnitY);
                RayHit hit;
                if (physics.Raycast(in ray, Down, still, out hit) && !(hit.Point.Y < height))
                {
                    height = hit.Point.Y;
                }

                break;
            }

            heights[i] = height;
        }
    }

    // The boxes round the still bodies that reach into the water's box from below, but for the Terrain's own tiles.
    private int Gather(in Bounds box, TerrainTable? ground)
    {
        PhysicsManager physics = _game.Physics;
        Bounds under = new Bounds(new Vector3(box.Min.X, box.Min.Y - Down, box.Min.Z), new Vector3(box.Max.X, box.Max.Y + Over, box.Max.Z));
        int found = physics.Overlap(in under, LayerMask.Of(PhysicsLayerType.Static), _found);
        int count = 0;
        for (int i = 0; i < found; i++)
        {
            Entity body = _found[i];
            if (ground is not null && ground.IsTile(body))
            {
                continue;
            }

            Bounds shape = physics.Shapes.GetBounds(physics.GetShape(body));
            Matrix4x4 place = _game.Transforms.GetWorld(body);
            _boxes[count] = shape.Transform(in place);
            count++;
        }

        return count;
    }
}
