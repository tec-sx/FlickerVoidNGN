namespace Straylight.Kits.Inventory;

/// <summary>What happened to an inventory: items came or went, its money changed, one was used, worn, taken off, or picked up from the world.</summary>
public enum InventoryEventType : byte
{
    Added,
    Removed,
    MoneyChanged,
    Used,
    Equipped,
    Unequipped,
    PickedUp,
}
