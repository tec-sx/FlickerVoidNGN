using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Inventory.Inventories;

/// <summary>Units of an item an inventory starts with.</summary>
public sealed class ItemEntry
{
    /// <summary>The <see cref="Items.ItemDefinition"/> data asset.</summary>
    [ContentFile(".fvdata", DataType = "item")]
    public string Item { get; set; } = string.Empty;

    public int Quantity { get; set; } = 1;
}
