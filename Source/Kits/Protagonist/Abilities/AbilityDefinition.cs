using System;
using System.Collections.Generic;
using Straylight.Framework.Rules;
using Straylight.Kits.Attributes;
using Straylight.Kits.Attributes.Numbers;

namespace Straylight.Kits.Abilities;

/// <summary>
/// Something a person can do because a modifier awake on the sheet grants it (<c>"type": "ability"</c>): picking a lock, a second
/// wind. It asks what it requires, takes its costs, plays a timeline of the user's setup or happens at once, and applies its effects
/// with the user as instigator.
/// </summary>
public sealed class AbilityDefinition : Definition
{
    public const int MostUses = 1000;
    public const float MostHours = 100000;

    /// <summary>What kinds of ability it is, which others block and cancel by.</summary>
    public Tag[] Tags = Array.Empty<Tag>();

    /// <summary>The action of the input map by which the player uses it; none for one used from a page, by a rule or by itself.</summary>
    public Tag Input;

    /// <summary>It goes on while its input is held and ends as it is let go; without, it ends by itself.</summary>
    public bool Hold;

    /// <summary>The event told of its person (<c>Person.Hit</c>), or a branch of them, at which it is used by itself.</summary>
    public Tag Trigger;

    /// <summary>What must hold to use it, and the check rolled once it is paid for.</summary>
    public Requirement Requires = new Requirement();

    /// <summary>The abilities that can't start while it runs.</summary>
    public Tag[] Blocks = Array.Empty<Tag>();

    /// <summary>The running abilities it cuts short as it starts.</summary>
    public Tag[] Cancels = Array.Empty<Tag>();

    /// <summary>What its user is tagged with while it runs.</summary>
    public Tag[] OwnedTags = Array.Empty<Tag>();

    public AbilityCost[] Costs = Array.Empty<AbilityCost>();

    /// <summary>How often it can be used until they come back; 0 for no end.</summary>
    [EditRange(0, MostUses)]
    public int Uses;

    /// <summary>The event told of its person that gives every use back; none: they never come back.</summary>
    public Tag UsesBack;

    /// <summary>The hours of the world's clock before it can be used again.</summary>
    [EditRange(0, MostHours)]
    public float Hours;

    public bool NeedsTarget;

    /// <summary>How near its target must be, in metres; 0 for anywhere.</summary>
    [EditRange(0, 1000)]
    public float Range;

    /// <summary>
    /// The timeline of its user's setup it plays (<c>"Use.Door"</c>), whose <c>Use</c> event, or its end when it has none, applies the
    /// effects. With none written, or none in the setup, they are applied at once.
    /// </summary>
    public string Timeline = string.Empty;

    public EffectList Effects = EffectList.Empty;

    /// <summary>What follows instead when its check fails: it is paid for and doesn't start.</summary>
    public EffectList FailedEffects = EffectList.Empty;

    public EffectList EndEffects = EffectList.Empty;

    /// <summary>What follows, instead of the end's, when it is cut short.</summary>
    public EffectList CancelEffects = EffectList.Empty;

    public override void OnLoaded(DefinitionLibrary library)
    {
        Ranges.Cut(library, this, "uses", ref Uses, 0, MostUses);
        Ranges.Cut(library, this, "hours", ref Hours, 0, MostHours);
        Ranges.Cut(library, this, "range", ref Range, 0, 1000);
        for (int i = 0; i < Costs.Length; i++)
        {
            AbilityCost cost = Costs[i];
            if (cost.Attribute.IsNone)
            {
                library.Tell(this, "a cost of it names no attribute, so it costs nothing.");
            }
            else if (cost.Attribute.Value is not null && cost.Attribute.Value.IsDerived)
            {
                library.Tell(this, "a cost of it is of an attribute worked out from others, which nothing can pay with, so it can't be used.");
            }

            Ranges.Cut(library, this, "value", ref cost.Value, -AttributeDefinition.MostNumber, AttributeDefinition.MostNumber);
            Ranges.Cut(library, this, "perLevel", ref cost.PerLevel, -AttributeDefinition.MostNumber, AttributeDefinition.MostNumber);
        }
    }

    public override string GetStandInKind()
    {
        return SheetTrial.Kind;
    }

    /// <summary>What its costs leave the person after one use at its first level.</summary>
    public override void Preview(DefinitionLibrary library, Definition standIn, List<PreviewLine> into)
    {
        SheetTrial person = new SheetTrial(library, (SheetDefinition)standIn, Tag.None);
        for (int i = 0; i < Costs.Length; i++)
        {
            library.Find(Costs[i].Attribute);
            AttributeDefinition? attribute = Costs[i].Attribute.Value;
            if (attribute is null)
            {
                continue;
            }

            float before = person.Get(attribute);
            float after = before + Costs[i].GetValue(1);
            PreviewLine line = person.MakeLine(attribute, before, after);
            into.Add(line);
        }
    }
}
