using Arch.Core;

using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Inventory.Items;

namespace FlickerVoid.EngineLegacy.Inventory.Outfits;

/// <summary>What a slot holds changed; an empty slot's item is null.</summary>
public readonly record struct EquipmentChangedEvent(Entity Owner, Tag Slot, ItemDefinition? OldItem, ItemDefinition? NewItem);
