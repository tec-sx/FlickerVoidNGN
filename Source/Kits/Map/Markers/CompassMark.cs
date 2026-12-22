using Straylight.Framework.Entities;

namespace Straylight.Kits.Map.Markers;

/// <summary>A marker as a compass shows it: its bearing from the way faced (radians, clockwise, from minus to plus half a turn), how far it is, its icon, and whether it is the waypoint.</summary>
public struct CompassMark
{
    public Entity Marker;
    public float Bearing;
    public float Distance;
    public string? Icon;
    public bool Tracked;
}
