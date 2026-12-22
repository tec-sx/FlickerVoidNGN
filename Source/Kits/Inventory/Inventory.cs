using System;
using Straylight.Framework.Rules;
using Straylight.Kits.Inventory.Items;

namespace Straylight.Kits.Inventory;

/// <summary>
/// What one entity carries: its stacks in the order they came, its money, its limits (stacks and kilograms; 0 for none) and what
/// it wears, a slot to an item. One object an owner, as inventories are few.
/// </summary>
public sealed class Inventory
{
    /// <summary>The most of an item one row or rule names.</summary>
    public const int MostCount = 100000;

    public const int MostMoney = 1000000000;

    public int Capacity;
    public float MaxWeight;
    public int Money;

    private ItemStack[] _stacks = new ItemStack[8];
    private int _count;
    private Tag[] _slots = new Tag[4];
    private ItemDefinition?[] _worn = new ItemDefinition?[4];
    private int _wornCount;

    public int StackCount
    {
        get
        {
            return _count;
        }
    }

    public ReadOnlySpan<ItemStack> Stacks
    {
        get
        {
            return new ReadOnlySpan<ItemStack>(_stacks, 0, _count);
        }
    }

    public float Weight
    {
        get
        {
            float total = 0;
            for (int i = 0; i < _count; i++)
            {
                total += _stacks[i].Item.Weight * _stacks[i].Count;
            }

            return total;
        }
    }

    public int Count(ItemDefinition item)
    {
        int total = 0;
        for (int i = 0; i < _count; i++)
        {
            if (_stacks[i].Item == item)
            {
                total += _stacks[i].Count;
            }
        }

        return total;
    }

    /// <summary>How many of an item of the category, or under it, are carried.</summary>
    public int CountTagged(Tag category, TagRegistry tags)
    {
        int total = 0;
        for (int i = 0; i < _count; i++)
        {
            if (tags.IsA(_stacks[i].Item.Category, category))
            {
                total += _stacks[i].Count;
            }
        }

        return total;
    }

    /// <summary>Puts in as many of the item as the limits take, topping up its last stack first; returns how many went in.</summary>
    public int Add(ItemDefinition item, int count)
    {
        int left = count;
        if (MaxWeight > 0 && item.Weight > 0)
        {
            float room = MaxWeight - Weight;
            int fits = (int)MathF.Floor((room / item.Weight) + 0.0001f);
            left = Math.Min(left, Math.Max(0, fits));
        }

        int wanted = left;

        // Only its last stack has room, as items are taken from the last one first.
        for (int i = _count - 1; i >= 0; i--)
        {
            if (_stacks[i].Item != item)
            {
                continue;
            }

            int space = left;
            if (item.MaxStack > 0)
            {
                space = Math.Clamp(item.MaxStack - _stacks[i].Count, 0, left);
            }

            _stacks[i].Count += space;
            left -= space;
            break;
        }

        while (left > 0)
        {
            if (Capacity > 0 && _count >= Capacity)
            {
                break;
            }

            int put = left;
            if (item.MaxStack > 0)
            {
                put = Math.Min(left, item.MaxStack);
            }

            if (_count == _stacks.Length)
            {
                Array.Resize(ref _stacks, _stacks.Length * 2);
            }

            _stacks[_count] = new ItemStack(item, put);
            _count++;
            left -= put;
        }

        return wanted - left;
    }

    /// <summary>Takes out up to so many of the item, from its last stacks first; returns how many came out.</summary>
    public int Remove(ItemDefinition item, int count)
    {
        int left = count;
        for (int i = _count - 1; i >= 0 && left > 0; i--)
        {
            if (_stacks[i].Item != item)
            {
                continue;
            }

            int take = Math.Min(left, _stacks[i].Count);
            RemoveAt(i, take);
            left -= take;
        }

        return count - left;
    }

    /// <summary>Takes so many out of one stack; an item worn is taken off as its last one goes.</summary>
    internal void RemoveAt(int at, int count)
    {
        ItemDefinition item = _stacks[at].Item;
        _stacks[at].Count -= count;
        if (_stacks[at].Count > 0)
        {
            return;
        }

        Array.Copy(_stacks, at + 1, _stacks, at, _count - at - 1);
        _count--;
        _stacks[_count] = default;
        if (IsWearing(item) && Count(item) == 0)
        {
            Unequip(item);
        }
    }

    public void Clear()
    {
        Array.Clear(_stacks, 0, _count);
        _count = 0;
        Array.Clear(_worn, 0, _wornCount);
        _wornCount = 0;
        Money = 0;
    }

    public int WornCount
    {
        get
        {
            return _wornCount;
        }
    }

    public Tag GetWornSlot(int index)
    {
        return _slots[index];
    }

    public ItemDefinition GetWorn(int index)
    {
        return _worn[index]!;
    }

    /// <summary>What is worn in the slot; null for nothing.</summary>
    public ItemDefinition? GetWorn(Tag slot)
    {
        for (int i = 0; i < _wornCount; i++)
        {
            if (_slots[i] == slot)
            {
                return _worn[i];
            }
        }

        return null;
    }

    public bool IsWearing(ItemDefinition item)
    {
        for (int i = 0; i < _wornCount; i++)
        {
            if (_worn[i] == item)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Wears a carried item in its slot, in place of what was there; the one taken off, or null.</summary>
    public ItemDefinition? Equip(ItemDefinition item)
    {
        for (int i = 0; i < _wornCount; i++)
        {
            if (_slots[i] == item.Slot)
            {
                ItemDefinition? before = _worn[i];
                _worn[i] = item;
                return before;
            }
        }

        if (_wornCount == _slots.Length)
        {
            Array.Resize(ref _slots, _slots.Length * 2);
            Array.Resize(ref _worn, _worn.Length * 2);
        }

        _slots[_wornCount] = item.Slot;
        _worn[_wornCount] = item;
        _wornCount++;
        return null;
    }

    /// <summary>Takes the item off; false when it was not worn.</summary>
    public bool Unequip(ItemDefinition item)
    {
        for (int i = 0; i < _wornCount; i++)
        {
            if (_worn[i] != item)
            {
                continue;
            }

            _wornCount--;
            _slots[i] = _slots[_wornCount];
            _worn[i] = _worn[_wornCount];
            _slots[_wornCount] = default;
            _worn[_wornCount] = null;
            return true;
        }

        return false;
    }
}
