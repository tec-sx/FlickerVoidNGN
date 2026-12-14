using FlickerVoid.EngineLegacy.Gameplay.Localization;
using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Maps.Markers;

/// <summary>Puts its entity on the maps, the minimap and the compass, as its marker definition describes.</summary>
public struct MapMarker
{
    public MapMarker()
    {
    }

    [ContentFile(".fvdata", DataType = "marker")]
    public string Definition { get; set; } = string.Empty;

    /// <summary>The name of this place, such as the inn's; empty uses the definition's name.</summary>
    public LocalizedText Label { get; set; } = new();

    /// <summary>Set to 1 once the place is discovered; needed by markers with a discovery fragment to keep it.</summary>
    public Tag DiscoveredFact { get; set; }

    public bool Enabled { get; set; } = true;
}
