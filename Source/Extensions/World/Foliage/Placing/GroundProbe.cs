using System;
using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Terrain;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics;
using Straylight.Framework.Physics.Layers;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Foliage.Placing;

/// <summary>
/// Asks whether a plant may stand at a place: what a ray down meets first must be the terrain, or an entity tagged
/// <c>Foliage.Ground</c>, so a house clears the meadow under it with no rule.
/// </summary>
internal sealed class GroundProbe
{
    public const string GroundTag = "Foliage.Ground";
    private const int MostLayers = 32;

    private readonly Game _game;
    private readonly TerrainTable? _terrain;
    private readonly Tag _ground;
    private readonly float[] _weights = new float[MostLayers];

    public GroundProbe(Game game, TerrainTable? terrain)
    {
        _game = game;
        _terrain = terrain;
        _ground = game.Tags.Declare(GroundTag);
    }

    /// <summary>Where the ground is between two heights, and how it lies; false where nothing may grow.</summary>
    public bool TryFind(float x, float z, float top, float bottom, out float height, out Vector3 normal)
    {
        height = 0;
        normal = Vector3.UnitY;
        Ray ray = new Ray(new Vector3(x, top, z), -Vector3.UnitY);
        LayerMask layers = LayerMask.Of(PhysicsLayerType.Static);
        RayHit hit;
        if (!_game.Physics.Raycast(in ray, top - bottom, layers, out hit))
        {
            return false;
        }

        if (_terrain is not null && _terrain.IsTile(hit.Entity))
        {
            return _terrain.TryGetHeight(x, z, out height) && _terrain.TryGetNormal(x, z, out normal);
        }

        height = hit.Point.Y;
        normal = hit.Normal;
        return _game.EntityTags.Has(hit.Entity, _ground);
    }

    /// <summary>The layer's place among the terrain's; -1 when it has none of the name.</summary>
    public int FindLayer(string name)
    {
        if (_terrain is null || !_terrain.HasGround)
        {
            return -1;
        }

        ReadOnlySpan<string> names = _terrain.LayerNames;
        for (int i = 0; i < names.Length; i++)
        {
            if (names[i].Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    public float GetWeight(int layer, float x, float z)
    {
        int count = _terrain!.GetLayerWeights(x, z, _weights);
        if (layer >= count)
        {
            return 0;
        }

        return _weights[layer];
    }
}
