using System.Numerics;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Terrain.Ground;

/// <summary>
/// A layer of the ground: its name for rules, its surface for sounds and its mean colour, linear, for rays and the map, with
/// those it has once the mood's leaves have turned and once they have fallen.
/// </summary>
public struct TerrainLayer
{
    public string Name;
    public Tag Surface;
    public Vector3 Color;
    public Vector3 Autumn;
    public Vector3 Winter;

    public TerrainLayer(string name, Tag surface, Vector3 color)
    {
        Name = name;
        Surface = surface;
        Color = color;
        Autumn = color;
        Winter = color;
    }
}
