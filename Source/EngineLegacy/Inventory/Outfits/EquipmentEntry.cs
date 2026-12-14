using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Inventory.Outfits;

/// <summary>An item worn in a slot from the start.</summary>
public sealed class EquipmentEntry
{
    public Tag Slot { get; set; }

    /// <summary>The <see cref="Items.ItemDefinition"/> data asset; a carried stack of it is worn.</summary>
    [ContentFile(".fvdata", DataType = "item")]
    public string Item { get; set; } = string.Empty;
}
