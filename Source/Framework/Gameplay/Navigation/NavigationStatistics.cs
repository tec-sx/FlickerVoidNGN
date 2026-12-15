namespace Straylight.Framework.Gameplay.Navigation;

/// <summary>What the last update did and what it cost: the ground's tiles and polygons, tiles built, ways found, movers moved, looks taken.</summary>
public struct NavigationStatistics
{
    public int Tiles;
    public int Polygons;
    public int TilesBuilt;
    public double BuildMilliseconds;
    public int Paths;
    public double PathMilliseconds;
    public int Movers;
    public int Moving;
    public int Perceivers;
    public int Looks;
    public double UpdateMilliseconds;
}
