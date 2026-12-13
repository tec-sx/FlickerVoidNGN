using Arch.Core;

using FlickerVoid.EngineLegacy.Inventory.Items;

namespace FlickerVoid.EngineLegacy.Inventory.Inventories;

/// <summary>An item was used from an inventory.</summary>
public readonly record struct ItemUsedEvent(Entity Owner, ItemDefinition Item);
