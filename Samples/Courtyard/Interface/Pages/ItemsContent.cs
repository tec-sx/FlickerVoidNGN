using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Interface.UI;
using Straylight.Framework.Interface.UI.Menus;
using Straylight.Kits.Interaction;
using Straylight.Kits.Inventory;
using Straylight.Kits.Inventory.Items;

namespace Straylight.Samples.Courtyard.Interface.Pages;

/// <summary>
/// The ITEMS page (Views/Pages/ItemsView.xaml): the owner's weight and money over a grid of its stacks, and the chosen stack's card with
/// its use and Wear or Take off. The grid is a fixed set of cells, filled again as the inventory changes.
/// </summary>
public sealed class ItemsContent : MenuContent
{
    public const int CellCount = 28;

    private static readonly PropertyChangedEventArgs WeightChanged = new PropertyChangedEventArgs(nameof(Weight));
    private static readonly PropertyChangedEventArgs MoneyChanged = new PropertyChangedEventArgs(nameof(Money));
    private static readonly PropertyChangedEventArgs SelectedChanged = new PropertyChangedEventArgs(nameof(Selected));
    private static readonly PropertyChangedEventArgs CardChanged = new PropertyChangedEventArgs(string.Empty);

    private readonly Game _game;
    private readonly Inventories _inventories;
    private readonly Interactions? _interactions;
    private readonly List<ItemCell> _cells = new List<ItemCell>();
    private readonly UICommand _use;
    private readonly UICommand _wear;
    private Entity _owner;
    private ItemCell? _selected;
    private object? _focused;
    private string _weight = string.Empty;
    private string _money = string.Empty;

    public ItemsContent(Game game, Inventories inventories, Interactions? interactions)
    {
        _game = game;
        _inventories = inventories;
        _interactions = interactions;
        Labels = new ItemsLabels(game.Texts);
        for (int i = 0; i < CellCount; i++)
        {
            _cells.Add(new ItemCell(this));
        }

        _use = new UICommand(UseSelected);
        _wear = new UICommand(ToggleWorn);
    }

    /// <summary>Whose inventory the page shows: the player as the page shows, where the game has interactions.</summary>
    public Entity Owner
    {
        get
        {
            return _owner;
        }

        set
        {
            _owner = value;
        }
    }

    public ItemsLabels Labels { get; }

    public List<ItemCell> Cells
    {
        get
        {
            return _cells;
        }
    }

    public string Weight
    {
        get
        {
            return _weight;
        }
    }

    public string Money
    {
        get
        {
            return _money;
        }
    }

    /// <summary>The cell in focus, told by the view; a filled one is chosen.</summary>
    public object? Focused
    {
        get
        {
            return _focused;
        }

        set
        {
            _focused = value;
            ItemCell? cell = value as ItemCell;
            if (cell is not null && !cell.IsEmpty)
            {
                Select(cell);
            }
        }
    }

    public ItemCell? Selected
    {
        get
        {
            return _selected;
        }
    }

    public string SelectedPicture
    {
        get
        {
            ItemDefinition? item = SelectedItem;
            if (item is null || item.Icon is null)
            {
                return string.Empty;
            }

            return item.Icon;
        }
    }

    public string SelectedName
    {
        get
        {
            ItemDefinition? item = SelectedItem;
            if (item is null)
            {
                return string.Empty;
            }

            return _game.Texts.Get(in item.Name);
        }
    }

    public string SelectedCategory
    {
        get
        {
            ItemDefinition? item = SelectedItem;
            if (item is null || item.Category.IsNone)
            {
                return string.Empty;
            }

            string name = _game.Tags.GetName(item.Category);
            int dot = name.LastIndexOf('.');
            return name.Substring(dot + 1).ToUpperInvariant();
        }
    }

    public string SelectedDescription
    {
        get
        {
            ItemDefinition? item = SelectedItem;
            if (item is null)
            {
                return string.Empty;
            }

            return _game.Texts.Get(in item.Description);
        }
    }

    public string SelectedWeight
    {
        get
        {
            ItemDefinition? item = SelectedItem;
            if (item is null)
            {
                return string.Empty;
            }

            return item.Weight.ToString("0.0", CultureInfo.InvariantCulture) + " kg";
        }
    }

    public string SelectedWorth
    {
        get
        {
            ItemDefinition? item = SelectedItem;
            if (item is null || item.Value == 0)
            {
                return string.Empty;
            }

            return item.Value.ToString(CultureInfo.InvariantCulture);
        }
    }

    public string SelectedDoes
    {
        get
        {
            ItemDefinition? item = SelectedItem;
            if (item is null || !item.Consumed)
            {
                return string.Empty;
            }

            return _game.Texts.Get(in CourtyardTexts.UsedUp);
        }
    }

    public string UseLabel
    {
        get
        {
            return _game.Texts.Get(in CourtyardTexts.Use);
        }
    }

    public UICommand UseCommand
    {
        get
        {
            return _use;
        }
    }

    public bool CanUse
    {
        get
        {
            ItemDefinition? item = SelectedItem;
            return item is not null && item.UseEffects.Effects.Length > 0;
        }
    }

    public string WearLabel
    {
        get
        {
            ItemDefinition? item = SelectedItem;
            Kits.Inventory.Inventory? inventory = _inventories.Get(_owner);
            if (item is not null && inventory is not null && inventory.IsWearing(item))
            {
                return _game.Texts.Get(in CourtyardTexts.TakeOff);
            }

            return _game.Texts.Get(in CourtyardTexts.Wear);
        }
    }

    public UICommand ToggleWornCommand
    {
        get
        {
            return _wear;
        }
    }

    public bool CanWear
    {
        get
        {
            ItemDefinition? item = SelectedItem;
            return item is not null && !item.Slot.IsNone;
        }
    }

    private ItemDefinition? SelectedItem
    {
        get
        {
            if (_selected is null)
            {
                return null;
            }

            return _selected.Item;
        }
    }

    public override void Show()
    {
        if (_interactions is not null)
        {
            _owner = _interactions.FindPlayer();
        }

        Fill(_inventories.Get(_owner));
    }

    public override void Refresh()
    {
        ReadOnlySpan<InventoryEvent> events = _inventories.Events.AsSpan();
        for (int i = 0; i < events.Length; i++)
        {
            if (events[i].Owner == _owner)
            {
                Fill(_inventories.Get(_owner));
                return;
            }
        }
    }

    /// <summary>Chooses the cell, its card shown.</summary>
    public void Select(ItemCell cell)
    {
        if (ReferenceEquals(_selected, cell))
        {
            return;
        }

        if (_selected is not null)
        {
            _selected.SetSelected(false);
        }

        _selected = cell;
        cell.SetSelected(true);
        Notify(SelectedChanged);
        Notify(CardChanged);
    }

    /// <summary>Uses the chosen item, as its use button and Enter on its cell do.</summary>
    public void UseSelected()
    {
        ItemDefinition? item = SelectedItem;
        if (item is null)
        {
            return;
        }

        _inventories.Use(_owner, item);
        Fill(_inventories.Get(_owner));
    }

    private void ToggleWorn()
    {
        ItemDefinition? item = SelectedItem;
        Kits.Inventory.Inventory? inventory = _inventories.Get(_owner);
        if (item is null || inventory is null)
        {
            return;
        }

        if (inventory.IsWearing(item))
        {
            _inventories.Unequip(_owner, item);
        }
        else
        {
            _inventories.Equip(_owner, item);
        }

        Fill(_inventories.Get(_owner));
    }

    private void Fill(Kits.Inventory.Inventory? inventory)
    {
        string weight = string.Empty;
        string money = string.Empty;
        ReadOnlySpan<ItemStack> stacks = ReadOnlySpan<ItemStack>.Empty;
        if (inventory is not null)
        {
            stacks = inventory.Stacks;
            weight = inventory.Weight.ToString("0.0", CultureInfo.InvariantCulture);
            if (inventory.MaxWeight > 0)
            {
                weight = weight + " / " + inventory.MaxWeight.ToString("0", CultureInfo.InvariantCulture);
            }

            money = inventory.Money.ToString(CultureInfo.InvariantCulture);
        }

        if (!string.Equals(weight, _weight, StringComparison.Ordinal))
        {
            _weight = weight;
            Notify(WeightChanged);
        }

        if (!string.Equals(money, _money, StringComparison.Ordinal))
        {
            _money = money;
            Notify(MoneyChanged);
        }

        ItemDefinition? chosen = SelectedItem;
        ItemCell? keep = null;
        for (int i = 0; i < _cells.Count; i++)
        {
            ItemCell cell = _cells[i];
            if (i < stacks.Length)
            {
                ItemDefinition item = stacks[i].Item;
                string name = _game.Texts.Get(in item.Name);
                cell.Show(item, name, stacks[i].Count);
                if (ReferenceEquals(item, chosen))
                {
                    keep = cell;
                }
            }
            else
            {
                cell.Show(null, string.Empty, 0);
            }
        }

        if (keep is null && stacks.Length > 0)
        {
            keep = _cells[0];
        }

        if (keep is null)
        {
            if (_selected is not null)
            {
                _selected.SetSelected(false);
                _selected = null;
                Notify(SelectedChanged);
            }
        }
        else
        {
            if (_selected is not null && !ReferenceEquals(_selected, keep))
            {
                _selected.SetSelected(false);
            }

            _selected = keep;
            keep.SetSelected(true);
            Notify(SelectedChanged);
        }

        Notify(CardChanged);
    }
}
