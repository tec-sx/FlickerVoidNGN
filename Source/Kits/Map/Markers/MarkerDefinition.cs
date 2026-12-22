using Straylight.Framework.Rules;

namespace Straylight.Kits.Map.Markers;

/// <summary>
/// A kind of point of interest (<c>"type": "marker"</c>): an inn, a shop, a quest's goal. Its icon and priority (higher drawn on top),
/// the conditions it shows while (asked with the navigator as instigator and the marker as target), whether it shows on the map and
/// on the compass (within <c>compassRange</c> metres, 0 for any), and whether it must be discovered first, by coming within
/// <c>discoverRadius</c>, no more than <c>discoverHeight</c> above or below it (0 for any), or by the effect <c>discoverMarker</c>.
/// </summary>
public sealed class MarkerDefinition : Definition
{
    public int Priority;
    public ConditionSet VisibleWhen = ConditionSet.Empty;
    public bool OnMap = true;
    public bool OnCompass = true;
    public float CompassRange;
    public bool Discover;
    public float DiscoverRadius = 10;
    public float DiscoverHeight = 3;
}
