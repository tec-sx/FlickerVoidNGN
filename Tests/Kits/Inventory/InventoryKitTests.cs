using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Kits.Inventory.Items;

namespace Straylight.Kits.Inventory.Tests;

public sealed class InventoryKitTests : IDisposable
{
    private const string Ada = InventoryKitTestsBuilder.Ada;
    private const string Chest = InventoryKitTestsBuilder.Chest;

    private readonly InventoryKitTestsBuilder _builder = new InventoryKitTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void AnInventoryReadsItsItemsAndStacksThemByTheirSize()
    {
        _builder.WithAda("\"inventory\": { \"money\": 4, \"items\": [ { \"item\": \"Item.Ale\", \"count\": 7 } ] }").Build();

        Inventory ada = _builder.Inventories.Get(_builder.Find(Ada))!;

        ada.StackCount.Should().Be(2);
        ada.Stacks[0].Count.Should().Be(5);
        ada.Count(_builder.Item("Item.Ale")).Should().Be(7);
        ada.Money.Should().Be(4);
        ada.Weight.Should().BeApproximately(3.5f, 0.001f);
    }

    [Fact]
    public void AnInventoryTakesNoMoreStacksOrKilogramsThanItsLimits()
    {
        _builder.WithAda("\"inventory\": { \"capacity\": 1, \"maxWeight\": 2 }").Build();
        Entity ada = _builder.Find(Ada);

        int ale = _builder.Inventories.Give(ada, _builder.Item("Item.Ale"), 9);
        int key = _builder.Inventories.Give(ada, _builder.Item("Item.Key"), 1);

        ale.Should().Be(4);
        key.Should().Be(0);
    }

    [Fact]
    public void ItemsAreGivenTakenAndAskedAboutByRules()
    {
        _builder.Build();

        _builder.Apply("{ \"type\": \"giveItem\", \"item\": \"Item.Ale\", \"count\": 3 }");
        _builder.Apply("{ \"type\": \"takeItem\", \"item\": \"Item.Ale\" }");
        _builder.Apply("{ \"type\": \"giveItem\", \"item\": \"Item.Food.Bread\" }");

        _builder.Count(Ada, "Item.Ale").Should().Be(2);
        _builder.Ask("{ \"type\": \"carries\", \"item\": \"Item.Ale\", \"count\": 2 }").Should().BeTrue();
        _builder.Ask("{ \"type\": \"carries\", \"item\": \"Item.Ale\", \"count\": 3 }").Should().BeFalse();
        _builder.Ask("{ \"type\": \"carries\", \"item\": \"Item.Key\", \"on\": \"target\" }").Should().BeTrue();
        _builder.Ask("{ \"type\": \"carriesTagged\", \"category\": \"Item.Food\" }").Should().BeTrue();
    }

    [Fact]
    public void MoneyIsGivenAndTakenButNeverPastNone()
    {
        _builder.Build();

        _builder.Apply("{ \"type\": \"giveMoney\", \"amount\": 5 }");
        _builder.Apply("{ \"type\": \"takeMoney\", \"amount\": 7 }");
        bool has = _builder.Ask("{ \"type\": \"hasMoney\", \"amount\": 5 }");
        _builder.Apply("{ \"type\": \"takeMoney\", \"amount\": 2 }");

        has.Should().BeTrue();
        _builder.Inventories.GetMoney(_builder.Find(Ada)).Should().Be(3);
    }

    [Fact]
    public void TakeAllLootsTheChestAndItsMoney()
    {
        _builder.Build();

        _builder.Apply("{ \"type\": \"takeAll\" }");

        _builder.Count(Ada, "Item.Key").Should().Be(1);
        _builder.Count(Ada, "Item.Ale").Should().Be(2);
        _builder.Inventories.GetMoney(_builder.Find(Ada)).Should().Be(3);
        _builder.Inventories.Get(_builder.Find(Chest))!.StackCount.Should().Be(0);
    }

    [Fact]
    public void UsingAConsumedItemUsesOneUpAndAppliesItsEffects()
    {
        _builder.WithAda("\"inventory\": { \"items\": [ { \"item\": \"Item.Oil\", \"count\": 2 } ] }").Build();

        bool used = _builder.Inventories.Use(_builder.Find(Ada), _builder.Item("Item.Oil"));

        used.Should().BeTrue();
        _builder.Count(Ada, "Item.Oil").Should().Be(1);
        _builder.Game.Facts.GetBool(_builder.Game.Tags.Get("Lamp.Lit")).Should().BeTrue();
    }

    [Fact]
    public void AnItemIsWornInItsSlotAndTakenOffWhenItLeaves()
    {
        _builder.WithAda("\"inventory\": { \"items\": [ { \"item\": \"Item.Coat\" } ] }").Build();
        Entity ada = _builder.Find(Ada);
        ItemDefinition coat = _builder.Item("Item.Coat");

        bool worn = _builder.Inventories.Equip(ada, coat);
        bool wearing = _builder.Ask("{ \"type\": \"wearing\", \"item\": \"Item.Coat\" }");
        _builder.Inventories.Take(ada, coat, 1);

        worn.Should().BeTrue();
        wearing.Should().BeTrue();
        _builder.Inventories.Get(ada)!.IsWearing(coat).Should().BeFalse();
        _builder.Inventories.Equip(ada, _builder.Item("Item.Ale")).Should().BeFalse();
    }

    [Fact]
    public void ASaveKeepsWhatIsCarriedTheMoneyAndWhatIsWorn()
    {
        _builder.WithAda("\"inventory\": { \"items\": [ { \"item\": \"Item.Coat\" } ] }").Build();
        Entity ada = _builder.Find(Ada);
        _builder.Inventories.Equip(ada, _builder.Item("Item.Coat"));
        _builder.Inventories.Give(ada, _builder.Item("Item.Ale"), 3);
        _builder.Inventories.ChangeMoney(ada, 9);
        _builder.Save();
        _builder.Inventories.Take(ada, _builder.Item("Item.Ale"), 3);
        _builder.Inventories.ChangeMoney(ada, -9);

        _builder.Load();
        Inventory loaded = _builder.Inventories.Get(_builder.Find(Ada))!;

        loaded.Count(_builder.Item("Item.Ale")).Should().Be(3);
        loaded.Money.Should().Be(9);
        loaded.IsWearing(_builder.Item("Item.Coat")).Should().BeTrue();
    }

    [Fact]
    public void APickupOfferOfTheInteractionKitTakesTheItemsLyingThere()
    {
        _builder.WithData("AleInteractable.sldata", """
            { "type": "interactable", "id": "Interactable.Ale", "offers": [ { "effects": [ { "type": "pickUp" } ] } ] }
            """).WithAda("\"inventory\": { }, \"interactor\": { \"definition\": \"Interactor.Person\", \"focus\": \"nearest\" }")
            .WithChest("\"pickup\": { \"item\": \"Item.Ale\", \"count\": 2 }, \"interactable\": { \"definition\": \"Interactable.Ale\" }").Build();
        _builder.Run();
        Entity chest = _builder.Find(Chest);

        _builder.Interaction.Interactions.Press(_builder.Find(Ada), _builder.Game.Tags.Get("Input.Use"));
        _builder.Run();
        InventoryEvent told = _builder.Inventories.Events.AsSpan()[^1];

        _builder.Count(Ada, "Item.Ale").Should().Be(2);
        told.Type.Should().Be(InventoryEventType.PickedUp);
        _builder.Game.Entities.IsAlive(chest).Should().BeFalse();
    }

    [Fact]
    public void WhatIsCarriedWornAndPaidMovesTheRulesNumber()
    {
        _builder.Build();
        _builder.Run();
        Entity ada = _builder.Find(InventoryKitTestsBuilder.Ada);
        RuleChanges changes = _builder.Game.RuleChanges;
        long start = changes.Number;

        _builder.Run();
        long calm = changes.Number;
        _builder.Inventories.Give(ada, _builder.Item("Item.Ale"), 1);
        long given = changes.Number;
        _builder.Inventories.ChangeMoney(ada, 1);

        calm.Should().Be(start);
        given.Should().BeGreaterThan(calm);
        changes.Number.Should().BeGreaterThan(given);
    }

    [Fact]
    public void NumbersOutOfTheirRangesAreHeldInsideThem()
    {
        _builder.WithAda("\"inventory\": { \"money\": -1e30, \"capacity\": -2 }")
            .WithChest("\"inventory\": { \"money\": 2000000000, \"items\": [ { \"item\": \"Item.Key\", \"count\": -3 }, { \"item\": \"Item.Coat\", \"count\": 1000000 } ] }").Build();
        Entity ada = _builder.Find(Ada);

        int full = _builder.Count(Chest, "Item.Coat");
        _builder.Apply("{ \"type\": \"takeAll\" }");
        _builder.Inventories.ChangeMoney(ada, int.MaxValue);

        full.Should().Be(Inventory.MostCount);
        _builder.Count(Ada, "Item.Key").Should().Be(1);
        _builder.Count(Ada, "Item.Coat").Should().Be(Inventory.MostCount);
        _builder.Inventories.GetMoney(ada).Should().Be(Inventory.MostMoney);
        _builder.Inventories.GetMoney(_builder.Find(Chest)).Should().Be(0);
    }

    [Fact]
    public void TakeAllLeavesWhatDoesNotFitAndTakesOffWhatWasWorn()
    {
        _builder.WithAda("\"inventory\": { \"capacity\": 2 }")
            .WithChest("\"inventory\": { \"items\": [ { \"item\": \"Item.Ale\", \"count\": 12 }, { \"item\": \"Item.Coat\" } ], \"worn\": [ \"Item.Coat\" ] }").Build();
        Inventory chest = _builder.Inventories.Get(_builder.Find(Chest))!;

        int moved = _builder.Inventories.MoveAll(_builder.Find(Chest), _builder.Find(Ada));

        moved.Should().Be(6);
        _builder.Count(Ada, "Item.Ale").Should().Be(5);
        chest.Count(_builder.Item("Item.Ale")).Should().Be(7);
        chest.WornCount.Should().Be(0);
    }
}
