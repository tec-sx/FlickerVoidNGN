namespace Straylight.Framework.Gameplay.Navigation;

/// <summary>What the last update did and what it cost: the ground's tiles and polygons, tiles built, ways found, movers moved, looks taken.</summary>
public struct NavigationStatistics
{
    public int Tiles;
    public int Polygons;
    public int TilesBuilt;

    /// <summary>Tiles whose ground changed and that are not built again yet: paths go over what was there.</summary>
    public int TilesWaiting;
    public double BuildMilliseconds;
    public int Paths;
    public double PathMilliseconds;

    /// <summary>Movers told to go whose way is found in a later update.</summary>
    public int PathsWaiting;
    public int Movers;
    public int Moving;
    public int Perceivers;
    public int Looks;
    public double UpdateMilliseconds;
}
