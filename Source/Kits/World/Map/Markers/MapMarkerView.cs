using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Texts;

namespace Straylight.Kits.Map.Markers;

/// <summary>A marker as a map shows it: where on the layer's picture (0 to 1 across and down), its name and icon, and whether it is the waypoint.</summary>
public struct MapMarkerView
{
    public Entity Marker;
    public Vector2 Place;
    public LocalizedText Name;
    public string? Icon;
    public int Priority;
    public bool Tracked;
}
