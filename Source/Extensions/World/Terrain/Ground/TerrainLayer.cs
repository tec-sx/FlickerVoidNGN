using System.Numerics;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Terrain.Ground;

/// <summary>A layer of the ground: its name for rules, its surface for sounds and its mean colour, linear, for rays and the map.</summary>
public struct TerrainLayer
{
    public string Name;
    public Tag Surface;
    public Vector3 Color;

    public TerrainLayer(string name, Tag surface, Vector3 color)
    {
        Name = name;
        Surface = surface;
        Color = color;
    }
}
