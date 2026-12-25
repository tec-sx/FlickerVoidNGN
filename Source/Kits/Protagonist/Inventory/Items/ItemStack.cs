namespace Straylight.Kits.Inventory.Items;

/// <summary>A stack in an inventory: an item and how many.</summary>
public struct ItemStack
{
    public ItemDefinition Item;
    public int Count;

    public ItemStack(ItemDefinition item, int count)
    {
        Item = item;
        Count = count;
    }
}
