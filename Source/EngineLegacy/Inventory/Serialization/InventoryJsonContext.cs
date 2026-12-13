using System.Text.Json.Serialization;

using FlickerVoid.EngineLegacy.Inventory.Inventories;
using FlickerVoid.EngineLegacy.Inventory.Items;
using FlickerVoid.EngineLegacy.Inventory.Loot;
using FlickerVoid.EngineLegacy.Inventory.Outfits;
using FlickerVoid.EngineLegacy.Inventory.Pickups;
using FlickerVoid.EngineLegacy.Inventory.Rules;
using FlickerVoid.EngineLegacy.Runtime.Serialization;

namespace FlickerVoid.EngineLegacy.Inventory.Serialization;

/// <summary>Source-generated JSON for item definitions, their fragments, the inventory conditions and effects, the components scenes hold and what saves keep.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true, Converters = [typeof(TagJsonConverter)])]
[JsonSerializable(typeof(ItemDefinition))]
[JsonSerializable(typeof(UsableFragment))]
[JsonSerializable(typeof(ChargesFragment))]
[JsonSerializable(typeof(ValueFragment))]
[JsonSerializable(typeof(EquippableFragment))]
[JsonSerializable(typeof(ContainerFragment))]
[JsonSerializable(typeof(IsWearingCondition))]
[JsonSerializable(typeof(LootTableDefinition))]
[JsonSerializable(typeof(GiveLootEffect))]
[JsonSerializable(typeof(HasItemCondition))]
[JsonSerializable(typeof(HasItemWithTagCondition))]
[JsonSerializable(typeof(HasMoneyCondition))]
[JsonSerializable(typeof(GiveItemEffect))]
[JsonSerializable(typeof(TakeItemEffect))]
[JsonSerializable(typeof(GiveMoneyEffect))]
[JsonSerializable(typeof(TakeMoneyEffect))]
[JsonSerializable(typeof(PickUpEffect))]
[JsonSerializable(typeof(UseInPlaceEffect))]
[JsonSerializable(typeof(Inventories.Inventory))]
[JsonSerializable(typeof(Pickup))]
[JsonSerializable(typeof(Equipment))]
[JsonSerializable(typeof(Lootable))]
[JsonSerializable(typeof(Stolen))]
[JsonSerializable(typeof(ChargesLeft))]
[JsonSerializable(typeof(SavedInventory))]
[JsonSerializable(typeof(SavedEquipment))]
[JsonSerializable(typeof(SavedPickup))]
public sealed partial class InventoryJsonContext : JsonSerializerContext;
