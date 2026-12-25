using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Kits.Map;

/// <summary>
/// The kit's effects: <c>discoverMarker</c> and <c>trackMarker</c> (the marker named by <c>marker</c>, an id, else the target) and
/// <c>clearWaypoint</c>.
/// </summary>
public sealed class MapEffect : Effect
{
    public MapRuleType Type;
    public EntityId Marker;

    private readonly Maps _maps;
    private readonly EntityNames _names;

    public MapEffect(Maps maps, EntityNames names)
    {
        _maps = maps;
        _names = names;
    }

    public override void Apply(in RuleContext context)
    {
        if (Type == MapRuleType.ClearWaypoint)
        {
            _maps.ClearWaypoint();
            return;
        }

        Entity marker = context.Target;
        if (!Marker.IsNone)
        {
            marker = _names.Find(Marker);
        }

        if (Type == MapRuleType.Track)
        {
            _maps.Track(marker);
        }
        else
        {
            _maps.Discover(marker);
        }
    }
}
