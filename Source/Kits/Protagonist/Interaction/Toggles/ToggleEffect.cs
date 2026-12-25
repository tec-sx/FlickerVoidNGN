using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Kits.Interaction.Toggles;

/// <summary>
/// The effect "toggle": <c>{ "type": "toggle", "entity": "&lt;id&gt;", "to": true }</c> turns the thing's toggle to a side, or to the
/// other side when <c>to</c> is not written, and applies that side's effects with the same instigator.
/// </summary>
public sealed class ToggleEffect : Effect
{
    public const string Name = "toggle";

    private readonly ToggleKind _toggles;
    private readonly EntityNames _names;
    private readonly RuleThing _thing;
    private readonly bool _flips;
    private readonly bool _to;

    public ToggleEffect(ToggleKind toggles, EntityNames names, RuleThing thing, bool flips, bool to)
    {
        _toggles = toggles;
        _names = names;
        _thing = thing;
        _flips = flips;
        _to = to;
    }

    public override void Apply(in RuleContext context)
    {
        Entity entity = _thing.Find(in context, _names);
        bool on = _to;
        if (_flips)
        {
            on = !_toggles.IsOn(entity);
        }

        RuleContext turned = new RuleContext(context.Instigator, entity, context.Facts, context.Tags, context.Entities);
        _toggles.Set(entity, on, in turned);
    }
}
