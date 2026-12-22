using System;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Events;
using Straylight.Framework.Rules;
using Straylight.Kits.Inventory.Items;
using Straylight.Kits.Inventory.Pickups;

namespace Straylight.Kits.Inventory;

/// <summary>
/// The inventories of a game, ported from the old engine's: items given, taken, moved between owners (a chest looted, a trade),
/// used (their effects applied with the owner as instigator, one used up when it is consumed), worn in their slots, picked up from
/// the world, and money. Every change is told in the kit's event list.
/// </summary>
public sealed class Inventories
{
    public readonly InventoryKind Owners;
    public readonly PickupKind Pickups;
    public readonly EventList<InventoryEvent> Events;

    private readonly Game _game;

    public Inventories(Game game, InventoryKind owners, PickupKind pickups, EventList<InventoryEvent> events)
    {
        _game = game;
        Owners = owners;
        Pickups = pickups;
        Events = events;
    }

    public Inventory? Get(Entity owner)
    {
        return Owners.Get(owner);
    }

    /// <summary>The item of the id; null when the data has none.</summary>
    public ItemDefinition? FindItem(Tag id)
    {
        ItemDefinition? item;
        _game.Definitions.TryGet<ItemDefinition>(id, out item);
        return item;
    }

    public int Count(Entity owner, ItemDefinition item)
    {
        Inventory? inventory = Owners.Get(owner);
        if (inventory is null)
        {
            return 0;
        }

        return inventory.Count(item);
    }

    /// <summary>Gives the owner as many of the item as it can carry; returns how many it took.</summary>
    public int Give(Entity owner, ItemDefinition item, int count)
    {
        Inventory? inventory = Owners.Get(owner);
        if (inventory is null || count <= 0)
        {
            return 0;
        }

        int added = inventory.Add(item, count);
        if (added > 0)
        {
            Tell(InventoryEventType.Added, owner, item, added);
        }

        return added;
    }

    /// <summary>Takes up to so many of the item from the owner; returns how many came.</summary>
    public int Take(Entity owner, ItemDefinition item, int count)
    {
        Inventory? inventory = Owners.Get(owner);
        if (inventory is null || count <= 0)
        {
            return 0;
        }

        bool worn = inventory.IsWearing(item);
        int removed = inventory.Remove(item, count);
        TellRemoved(owner, inventory, item, removed, worn);
        return removed;
    }

    /// <summary>Moves up to so many of the item from one owner to another, as many as the other can carry; returns how many moved.</summary>
    public int Move(Entity from, Entity to, ItemDefinition item, int count)
    {
        Inventory? source = Owners.Get(from);
        Inventory? target = Owners.Get(to);
        if (source is null || target is null)
        {
            return 0;
        }

        int have = Math.Min(count, source.Count(item));
        int moved = Give(to, item, have);
        Take(from, item, moved);
        return moved;
    }

    /// <summary>Moves everything one owner has, and its money, to another, as far as the other can carry: a chest looted.</summary>
    public int MoveAll(Entity from, Entity to)
    {
        Inventory? source = Owners.Get(from);
        if (source is null || Owners.Get(to) is null || from == to)
        {
            return 0;
        }

        int moved = 0;
        for (int i = source.StackCount - 1; i >= 0; i--)
        {
            ItemStack stack = source.Stacks[i];
            int given = Give(to, stack.Item, stack.Count);
            if (given == 0)
            {
                continue;
            }

            bool worn = source.IsWearing(stack.Item);
            source.RemoveAt(i, given);
            TellRemoved(from, source, stack.Item, given, worn);
            moved += given;
        }

        int money = source.Money;
        if (money > 0)
        {
            ChangeMoney(from, -money);
            ChangeMoney(to, money);
        }

        return moved;
    }

    public int GetMoney(Entity owner)
    {
        Inventory? inventory = Owners.Get(owner);
        if (inventory is null)
        {
            return 0;
        }

        return inventory.Money;
    }

    /// <summary>Adds money (or takes it, below zero, never past none), up to <see cref="Inventory.MostMoney"/>; false when the owner has no inventory or too little.</summary>
    public bool ChangeMoney(Entity owner, int amount)
    {
        Inventory? inventory = Owners.Get(owner);
        if (inventory is null || (long)inventory.Money + amount < 0)
        {
            return false;
        }

        inventory.Money = (int)Math.Min((long)inventory.Money + amount, Inventory.MostMoney);
        Tell(InventoryEventType.MoneyChanged, owner, null, amount);
        return true;
    }

    /// <summary>Uses one of a carried item: its effects with the owner as instigator and target, one used up when it is consumed.</summary>
    public bool Use(Entity owner, ItemDefinition item)
    {
        if (Count(owner, item) == 0)
        {
            return false;
        }

        if (item.Consumed)
        {
            Take(owner, item, 1);
        }

        Tell(InventoryEventType.Used, owner, item, 1);
        RuleContext context = new RuleContext(owner, owner, _game.Facts, _game.EntityTags, _game.Entities);
        item.UseEffects.Apply(in context);
        return true;
    }

    /// <summary>Wears a carried item that has a slot, taking off what was there; false when it can't be worn.</summary>
    public bool Equip(Entity owner, ItemDefinition item)
    {
        Inventory? inventory = Owners.Get(owner);
        if (inventory is null || item.Slot.IsNone || inventory.Count(item) == 0 || inventory.IsWearing(item))
        {
            return false;
        }

        ItemDefinition? before = inventory.Equip(item);
        if (before is not null)
        {
            Tell(InventoryEventType.Unequipped, owner, before, 1);
        }

        Tell(InventoryEventType.Equipped, owner, item, 1);
        return true;
    }

    public bool Unequip(Entity owner, ItemDefinition item)
    {
        Inventory? inventory = Owners.Get(owner);
        if (inventory is null || !inventory.Unequip(item))
        {
            return false;
        }

        Tell(InventoryEventType.Unequipped, owner, item, 1);
        return true;
    }

    /// <summary>The picker takes the items lying there, as many as it can carry; a pickup taken whole is destroyed. Returns how many.</summary>
    public int PickUp(Entity picker, Entity thing)
    {
        int at;
        if (!Pickups.Table.TryGetRow(thing, out at))
        {
            return 0;
        }

        Pickup lying = Pickups.Table.Rows[at];
        int taken = Give(picker, lying.Item, lying.Count);
        if (taken == 0)
        {
            return 0;
        }

        Tell(InventoryEventType.PickedUp, picker, lying.Item, taken);
        if (taken >= lying.Count)
        {
            Pickups.Table.Remove(thing);
            _game.Entities.Destroy(thing);
        }
        else
        {
            Pickups.Table.Rows[at].Count = lying.Count - taken;
        }

        return taken;
    }

    private void TellRemoved(Entity owner, Inventory inventory, ItemDefinition item, int count, bool worn)
    {
        if (count > 0)
        {
            Tell(InventoryEventType.Removed, owner, item, count);
        }

        if (worn && !inventory.IsWearing(item))
        {
            Tell(InventoryEventType.Unequipped, owner, item, 1);
        }
    }

    private void Tell(InventoryEventType type, Entity owner, ItemDefinition? item, int count)
    {
        InventoryEvent told = new InventoryEvent();
        told.Type = type;
        told.Owner = owner;
        told.Item = item;
        told.Count = count;
        Events.Add(in told);
        _game.RuleChanges.Move();
    }
}
