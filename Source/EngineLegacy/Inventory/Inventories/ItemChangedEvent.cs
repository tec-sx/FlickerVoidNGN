using Arch.Core;

using FlickerVoid.EngineLegacy.Inventory.Items;

namespace FlickerVoid.EngineLegacy.Inventory.Inventories;

/// <summary>Units of an item were added to or removed from an inventory; the quantities are totals across its stacks.</summary>
public readonly record struct ItemChangedEvent(Entity Owner, ItemDefinition Item, int OldQuantity, int NewQuantity);
