using Straylight.Framework.Rules;
using Straylight.Framework.Texts;

namespace Straylight.Kits.Map.Markers;

/// <summary>A point of interest, a row of the <c>mapMarker</c> kind: its definition, its own name (none: the definition's), the fact set once it is found, whether it is on, found and shown now.</summary>
public struct MapMarker
{
    public MarkerDefinition Definition;
    public LocalizedText Label;
    public Tag DiscoveredFact;
    public bool Enabled;
    public bool Discovered;
    public bool Visible;
}
