using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Inventory.Items;

namespace FlickerVoid.EngineLegacy.Inventory.Outfits;

/// <summary>An item worn in a slot, and the carried stack worn (<see cref="Guid.Empty"/> for an item worn without being carried).</summary>
public sealed record EquippedItem(Tag Slot, ItemDefinition Item, Guid Stack);
