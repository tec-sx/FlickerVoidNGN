using Straylight.Kits.Inventory.Items;

namespace Straylight.Kits.Inventory.Pickups;

/// <summary>An item lying in the world, a row of the <c>pickup</c> kind: which and how many.</summary>
public struct Pickup
{
    public ItemDefinition Item;
    public int Count;
}
