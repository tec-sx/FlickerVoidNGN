using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Kits.Map.Markers;

/// <summary>The condition "discovered": the marker named by <c>marker</c> (an id, else the target) was found. <c>{ "type": "discovered", "marker": "&lt;id&gt;" }</c></summary>
public sealed class DiscoveredCondition : Condition
{
    public EntityId Marker;

    private readonly Maps _maps;
    private readonly EntityNames _names;

    public DiscoveredCondition(Maps maps, EntityNames names)
    {
        _maps = maps;
        _names = names;
    }

    public override bool Evaluate(in RuleContext context)
    {
        Entity marker = context.Target;
        if (!Marker.IsNone)
        {
            marker = _names.Find(Marker);
        }

        return _maps.IsDiscovered(marker);
    }
}
