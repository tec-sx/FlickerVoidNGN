using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;

namespace Straylight.Kits.Abilities;

/// <summary>One thing that happened to an ability somebody used.</summary>
public struct AbilityEvent
{
    public AbilityEventType Type;
    public Entity User;
    public Entity Target;
    public Tag Ability;

    /// <summary>What a refused one lacked.</summary>
    public LocalizedText Needs;
}
