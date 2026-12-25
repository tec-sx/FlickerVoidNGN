namespace Straylight.Kits.Map;

/// <summary>What happened on the maps: a marker was found, came into sight or went out of it, the waypoint changed, or the map in use did.</summary>
public enum MapEventType : byte
{
    Discovered,
    Shown,
    Hidden,
    WaypointChanged,
    MapChanged,
}
