namespace Straylight.Kits.Inventory;

/// <summary>Which of the kit's conditions or effects a rule is.</summary>
public enum InventoryRuleType : byte
{
    Carries,
    CarriesTagged,
    HasMoney,
    Wearing,
    GiveItem,
    TakeItem,
    GiveMoney,
    TakeMoney,
    TakeAll,
    PickUp,
}
