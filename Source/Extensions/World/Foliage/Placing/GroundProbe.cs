using System;
using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Terrain;
using Straylight.Extensions.Water;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics;
using Straylight.Framework.Physics.Layers;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Foliage.Placing;

/// <summary>
/// Asks the terrain, the bodies and the water whether a plant may stand at a place. What a ray down meets first must be the terrain, or an
/// entity tagged <c>Foliage.Ground</c>, so a house clears the meadow under it with no rule; a brush stands plants on anything.
/// </summary>
internal sealed class GroundProbe
{
    public const string GroundTag = "Foliage.Ground";

    /// <summary>How far from its edge the water is looked for; past it a rule takes the shore for far away.</summary>
    public const float ShoreRange = 32;
    private const int MostLayers = 32;

    private readonly Game _game;
    private readonly TerrainTable? _terrain;
    private readonly WaterTable? _waters;
    private readonly Tag _ground;
    private readonly float[] _weights = new float[MostLayers];

    public GroundProbe(Game game, TerrainTable? terrain, WaterTable? waters)
    {
        _game = game;
        _terrain = terrain;
        _waters = waters;
        _ground = game.Tags.Declare(GroundTag);
    }

    /// <summary>Where the ground is between two heights, and how it lies; false where nothing may grow.</summary>
    public bool TryFind(float x, float z, float top, float bottom, out Vector3 position, out Vector3 normal)
    {
        Entity body;
        return TryFindAny(x, z, top, bottom, out position, out normal, out body) && (body.IsNone || _game.EntityTags.Has(body, _ground));
    }

    /// <summary>What lies uppermost between two heights: the terrain, or a body that stands still.</summary>
    public bool TryFindAny(float x, float z, float top, float bottom, out Vector3 position, out Vector3 normal, out Entity body)
    {
        position = new Vector3(x, bottom, z);
        normal = Vector3.UnitY;
        body = Entity.None;
        // The terrain's own heights hold while its bodies still wait to be built.
        float height;
        bool found = false;
        if (_terrain is not null && _terrain.TryGetHeight(x, z, out height) && height <= top && height >= bottom)
        {
            position.Y = height;
            found = _terrain.TryGetNormal(x, z, out normal);
        }

        Ray ray = new Ray(new Vector3(x, top, z), -Vector3.UnitY);
        LayerMask layers = LayerMask.Of(PhysicsLayerType.Static);
        RayHit hit;
        if (!_game.Physics.Raycast(in ray, top - position.Y, layers, out hit) || (_terrain is not null && _terrain.IsTile(hit.Entity)))
        {
            return found;
        }

        position.Y = hit.Point.Y;
        normal = hit.Normal;
        body = hit.Entity;
        return true;
    }

    /// <summary>The number of the rule's layer among the terrain's, -1 for a rule without one; false when the ground has none of the name.</summary>
    public bool TryFindLayer(in PlantRule rule, out int layer)
    {
        layer = -1;
        if (rule.Layer.Length == 0)
        {
            return true;
        }

        if (_terrain is null || !_terrain.HasGround)
        {
            return false;
        }

        ReadOnlySpan<string> names = _terrain.LayerNames;
        for (int i = 0; i < names.Length; i++)
        {
            if (names[i].Equals(rule.Layer, StringComparison.OrdinalIgnoreCase))
            {
                layer = i;
                return true;
            }
        }

        return false;
    }

    /// <summary>What a place on the ground leaves of the rule's density, from 0 to 1.</summary>
    public float Pass(in PlantRule rule, int layer, Vector3 position, Vector3 normal)
    {
        float pass = rule.PassGround(position.Y, normal);
        if (pass > 0 && layer >= 0)
        {
            float weight = 0;
            if (layer < _terrain!.GetLayerWeights(position.X, position.Z, _weights))
            {
                weight = _weights[layer];
            }

            pass *= Math.Clamp((weight - rule.LayerLeast) * 4 + 1, 0, 1);
        }

        return pass * PassWater(in rule, position);
    }

    private float PassWater(in PlantRule rule, Vector3 position)
    {
        float depth = 0;
        float shore = PlantRule.MostShore;
        if (_waters is not null && _waters.Count > 0)
        {
            float level;
            if (_waters.TryGetLevel(position.X, position.Z, out level, out depth))
            {
                // Of what stands out of the water only the foot matters: a rock in a lake is dry ground.
                depth = Math.Clamp(level - position.Y, 0, depth);
            }

            float found;
            if (depth > 0)
            {
                shore = 0;
            }
            else if (rule.AsksShore && _waters.TryGetShoreDistance(position.X, position.Z, ShoreRange, out found))
            {
                shore = found;
            }
        }

        return rule.PassWater(depth, shore);
    }
}
