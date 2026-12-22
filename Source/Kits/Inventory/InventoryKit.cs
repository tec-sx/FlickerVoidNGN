using Straylight.Framework;
using Straylight.Framework.Events;
using Straylight.Kits.Inventory.Items;
using Straylight.Kits.Inventory.Pickups;

namespace Straylight.Kits.Inventory;

/// <summary>
/// The inventory kit, a module a game lists: the data <c>item</c>; the scene kinds <c>inventory</c> and <c>pickup</c>; the
/// conditions <c>carries</c>, <c>carriesTagged</c>, <c>hasMoney</c> and <c>wearing</c>; the effects <c>giveItem</c>, <c>takeItem</c>,
/// <c>giveMoney</c>, <c>takeMoney</c>, <c>takeAll</c> and <c>pickUp</c>; and the event list of <see cref="InventoryEvent"/>.
/// </summary>
public sealed class InventoryKit : GameModule
{
    private Inventories? _inventories;
    private InventorySystem? _system;

    public override string Name
    {
        get
        {
            return "Inventory";
        }
    }

    public Inventories Inventories
    {
        get
        {
            return _inventories!;
        }
    }

    public override void Load(Game game)
    {
        InventoryJson json = new InventoryJson(game.Rules.CreateJsonOptions());
        game.Definitions.RegisterKind("item", json.ItemDefinition);
        InventoryKind owners = new InventoryKind(game.Definitions, game.Tags);
        PickupKind pickups = new PickupKind(game.Definitions, game.Tags);
        game.Components.Register(owners);
        game.Components.Register(pickups);
        game.Tags.Declare("Item");
        EventList<InventoryEvent> events = game.Events.Declare<InventoryEvent>(this);
        _inventories = new Inventories(game, owners, pickups, events);
        InventoryRuleReader reader = new InventoryRuleReader(_inventories, game.Definitions, game.Tags);
        reader.Register(game.Rules);
        _system = new InventorySystem(_inventories);
        game.Frame.Add(FramePhaseType.Logic, _system, InventorySystem.Order);
    }

    public override void Unload(Game game)
    {
        if (_system is not null)
        {
            game.Frame.Remove(_system);
        }
    }
}
