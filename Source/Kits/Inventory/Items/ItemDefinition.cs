using Straylight.Framework.Rules;

namespace Straylight.Kits.Inventory.Items;

/// <summary>
/// A kind of item (<c>"type": "item"</c>): its category, the kilograms of one, how many one stack holds (0 for no end, 1 for one
/// each), what it is worth, whether it is the story's (never dropped or given), what using one does and whether it is used up, and
/// the slot it is worn in (none: never worn).
/// </summary>
public sealed class ItemDefinition : Definition
{
    public Tag Category;
    public float Weight = 0.1f;
    public int MaxStack;
    public int Value;
    public bool QuestItem;
    public EffectList UseEffects = EffectList.Empty;
    public bool Consumed;
    public Tag Slot;
}
