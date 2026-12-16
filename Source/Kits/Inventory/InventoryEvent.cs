using Straylight.Framework.Entities;

namespace Straylight.Kits.Inventory;

/// <summary>One change of an inventory this frame, in the kit's event list; the count is the items or the money moved.</summary>
public struct InventoryEvent
{
    public InventoryEventType Type;
    public Entity Owner;
    public ItemDefinition? Item;
    public int Count;
}
