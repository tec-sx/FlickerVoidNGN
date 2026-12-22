using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Kits.Interaction.Locks;

/// <summary>The effects "lock" and "unlock": <c>{ "type": "unlock", "entity": "&lt;id&gt;" }</c>, the target when no entity is named.</summary>
public sealed class SetLockedEffect : Effect
{
    public const string LockName = "lock";
    public const string UnlockName = "unlock";

    private readonly LockKind _locks;
    private readonly EntityNames _names;
    private readonly RuleThing _thing;
    private readonly bool _locked;

    public SetLockedEffect(LockKind locks, EntityNames names, RuleThing thing, bool locked)
    {
        _locks = locks;
        _names = names;
        _thing = thing;
        _locked = locked;
    }

    public override void Apply(in RuleContext context)
    {
        Entity entity = _thing.Find(in context, _names);
        _locks.SetLocked(entity, _locked);
    }
}
