using Straylight.Framework;

namespace Straylight.Kits.Inventory;

/// <summary>Clears the kit's events first in the frame, so its readers see each change of the frame before once.</summary>
public sealed class InventorySystem : GameSystem
{
    public const int Order = -1000;

    private readonly Inventories _inventories;

    public InventorySystem(Inventories inventories)
        : base("inventory")
    {
        _inventories = inventories;
        RunsWhilePaused = true;
    }

    public override void Update(in FrameTime time)
    {
        _inventories.Events.Clear();
    }
}
