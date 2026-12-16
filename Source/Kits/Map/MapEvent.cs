using Straylight.Framework.Entities;

namespace Straylight.Kits.Map;

/// <summary>One change of the maps this frame, in the kit's event list.</summary>
public struct MapEvent
{
    public MapEventType Type;
    public Entity Marker;
    public MapDefinition? Map;
    public int Layer;
}
