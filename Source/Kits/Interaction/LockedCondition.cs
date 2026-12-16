using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;

namespace Straylight.Kits.Interaction;

/// <summary>
/// The condition "locked": the thing's lock is locked. <c>{ "type": "locked", "entity": "&lt;id&gt;" }</c>; its failure text, when
/// not written, is what the lock says it needs.
/// </summary>
public sealed class LockedCondition : Condition
{
    public const string Name = "locked";

    private readonly LockKind _locks;
    private readonly EntityNames _names;
    private readonly RuleThing _thing;

    public LockedCondition(LockKind locks, EntityNames names, RuleThing thing)
    {
        _locks = locks;
        _names = names;
        _thing = thing;
    }

    public override bool Evaluate(in RuleContext context)
    {
        Entity entity = _thing.Find(in context, _names);
        return _locks.IsLocked(entity);
    }

    public static LockedCondition Read(LockKind locks, EntityNames names, JsonElement data)
    {
        RuleThing thing = RuleThing.Read(data);
        LockedCondition condition = new LockedCondition(locks, names, thing);
        JsonElement text;
        if (data.TryGetProperty("failureText"u8, out text))
        {
            condition.FailureText = LocalizedText.Read(text);
        }

        return condition;
    }
}
