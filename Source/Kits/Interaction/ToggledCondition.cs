using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;

namespace Straylight.Kits.Interaction;

/// <summary>The condition "toggledOn": the thing's toggle is on. <c>{ "type": "toggledOn", "entity": "&lt;id&gt;" }</c></summary>
public sealed class ToggledCondition : Condition
{
    public const string Name = "toggledOn";

    private readonly ToggleKind _toggles;
    private readonly EntityNames _names;
    private readonly RuleThing _thing;

    public ToggledCondition(ToggleKind toggles, EntityNames names, RuleThing thing)
    {
        _toggles = toggles;
        _names = names;
        _thing = thing;
    }

    public override bool Evaluate(in RuleContext context)
    {
        Entity entity = _thing.Find(in context, _names);
        return _toggles.IsOn(entity);
    }

    public static ToggledCondition Read(ToggleKind toggles, EntityNames names, JsonElement data)
    {
        RuleThing thing = RuleThing.Read(data);
        ToggledCondition condition = new ToggledCondition(toggles, names, thing);
        JsonElement text;
        if (data.TryGetProperty("failureText"u8, out text))
        {
            condition.FailureText = LocalizedText.Read(text);
        }

        return condition;
    }
}
