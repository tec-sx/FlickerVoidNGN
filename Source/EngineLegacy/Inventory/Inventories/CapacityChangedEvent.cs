using Arch.Core;

namespace FlickerVoid.EngineLegacy.Inventory.Inventories;

/// <summary>An inventory's weight, space or limits changed.</summary>
public readonly record struct CapacityChangedEvent(Entity Owner);
