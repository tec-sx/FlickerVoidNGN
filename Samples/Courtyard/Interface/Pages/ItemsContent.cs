using System;
using System.Collections.Generic;
using System.Globalization;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.UI.Menus;
using Straylight.Kits.Inventory;
using Straylight.Kits.Inventory.Items;

namespace Straylight.Samples.Courtyard.Interface.Pages;

/// <summary>
/// The ITEMS page (Pages/Items.slview): the player's weight and money over a grid of the stacks carried, and the chosen stack's card
/// with its use and Wear or Take off. The grid is a fixed set of cells, filled again as the inventory changes.
/// </summary>
public sealed partial class ItemsContent : MenuContent
{
    public const int CellCount = 28;

    private readonly Game _game;
    private readonly Inventories _inventories;
    private readonly List<ItemCell> _cells = new List<ItemCell>();
    private Entity _owner;
    private ItemCell? _selected;
    private string _weight = string.Empty;
    private int _money;

    public ItemsContent(Game game, Inventories inventories)
    {
        _game = game;
        _inventories = inventories;
        for (int i = 0; i < CellCount; i++)
        {
            _cells.Add(new ItemCell());
        }
    }

    public List<ItemCell> Cells
    {
        get
        {
            return _cells;
        }
    }

    /// <summary>What is carried and, where there is a limit, the most that can be.</summary>
    public string Weight
    {
        get
        {
            return _weight;
        }
    }

    public int Money
    {
        get
        {
            return _money;
        }
    }

    /// <summary>The cell whose card shows; null while nothing is carried.</summary>
    public ItemCell? Selected
    {
        get
        {
            return _selected;
        }

        set
        {
            if (_selected is not null)
            {
                _selected.IsSelected = false;
            }

            if (value is not null)
            {
                value.IsSelected = true;
            }

            Set(ref _selected, value);
        }
    }

    public override void Show()
    {
        _owner = _game.Player;
        Fill();
    }

    public override void Refresh()
    {
        ReadOnlySpan<InventoryEvent> events = _inventories.Events.AsSpan();
        for (int i = 0; i < events.Length; i++)
        {
            if (events[i].Owner == _owner)
            {
                Fill();
                return;
            }
        }
    }

    /// <summary>Uses the item of the cell, as Enter on it does.</summary>
    public void Use(ItemCell cell)
    {
        Selected = cell;
        UseSelected();
    }

    /// <summary>Uses the chosen item, as the card's button does.</summary>
    public void UseSelected()
    {
        if (_selected is null || _selected.Item is null)
        {
            return;
        }

        _inventories.Use(_owner, _selected.Item);
        Fill();
    }

    public void ToggleWorn()
    {
        ItemBag? bag = _inventories.Get(_owner);
        if (bag is null || _selected is null || _selected.Item is null)
        {
            return;
        }

        if (bag.IsWearing(_selected.Item))
        {
            _inventories.Unequip(_owner, _selected.Item);
        }
        else
        {
            _inventories.Equip(_owner, _selected.Item);
        }

        Fill();
    }

    // The item chosen stays so wherever its stack is now; with none left of it, the first is.
    private void Fill()
    {
        ItemBag? bag = _inventories.Get(_owner);
        ReadOnlySpan<ItemStack> stacks = ReadOnlySpan<ItemStack>.Empty;
        string weight = string.Empty;
        int money = 0;
        if (bag is not null)
        {
            stacks = bag.Stacks;
            money = bag.Money;
            weight = bag.Weight.ToString("0.0", CultureInfo.InvariantCulture);
            if (bag.MaxWeight > 0)
            {
                weight = weight + " / " + bag.MaxWeight.ToString("0", CultureInfo.InvariantCulture);
            }
        }

        Set(ref _weight, weight);
        Set(ref _money, money);
        ItemDefinition? chosen = null;
        if (_selected is not null)
        {
            chosen = _selected.Item;
        }

        ItemCell? selected = null;
        for (int i = 0; i < _cells.Count; i++)
        {
            ItemCell cell = _cells[i];
            if (i >= stacks.Length)
            {
                cell.Clear();
                continue;
            }

            ItemDefinition item = stacks[i].Item;
            string category = GetCategory(item.Category);
            cell.Show(item, category, stacks[i].Count, bag!.IsWearing(item));
            if (selected is null || (item == chosen && (cell == _selected || selected.Item != chosen)))
            {
                selected = cell;
            }
        }

        Selected = selected;
    }

    private string GetCategory(Tag category)
    {
        if (category.IsNone)
        {
            return string.Empty;
        }

        string name = _game.Tags.GetName(category);
        int dot = name.LastIndexOf('.');
        return name.Substring(dot + 1).ToUpperInvariant();
    }
}
