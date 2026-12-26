using System.Globalization;
using Straylight.Framework.Elements.Models;
using Straylight.Framework.Texts;
using Straylight.Kits.Inventory.Items;

namespace Straylight.Samples.Courtyard.Interface.Pages;

/// <summary>A cell of the ITEMS grid and, chosen, its card: a carried stack's item and how many, or nothing.</summary>
public sealed partial class ItemCell : ViewModel
{
    private ItemDefinition? _item;
    private string _category = string.Empty;
    private string _quantity = string.Empty;
    private bool _isWorn;
    private bool _isSelected;

    public ItemDefinition? Item
    {
        get
        {
            return _item;
        }
    }

    public bool IsEmpty
    {
        get
        {
            return _item is null;
        }
    }

    /// <summary>The icon's name, or empty for an item with none.</summary>
    public string Picture
    {
        get
        {
            if (_item is null || _item.Icon is null)
            {
                return string.Empty;
            }

            return _item.Icon;
        }
    }

    public LocalizedText Name
    {
        get
        {
            if (_item is null)
            {
                return LocalizedText.Empty;
            }

            return _item.Name;
        }
    }

    public LocalizedText Description
    {
        get
        {
            if (_item is null)
            {
                return LocalizedText.Empty;
            }

            return _item.Description;
        }
    }

    /// <summary>Its kind in capitals.</summary>
    public string Category
    {
        get
        {
            return _category;
        }
    }

    /// <summary>How many, where there is more than one.</summary>
    public string Quantity
    {
        get
        {
            return _quantity;
        }
    }

    public float Weight
    {
        get
        {
            if (_item is null)
            {
                return 0;
            }

            return _item.Weight;
        }
    }

    public int Worth
    {
        get
        {
            if (_item is null)
            {
                return 0;
            }

            return _item.Value;
        }
    }

    /// <summary>What using it does to it.</summary>
    public LocalizedText Does
    {
        get
        {
            if (_item is null || !_item.Consumed)
            {
                return LocalizedText.Empty;
            }

            return CourtyardTexts.UsedUp;
        }
    }

    public bool CanUse
    {
        get
        {
            return _item is not null && _item.UseEffects.Effects.Length > 0;
        }
    }

    public bool CanWear
    {
        get
        {
            return _item is not null && !_item.Slot.IsNone;
        }
    }

    public LocalizedText WearLabel
    {
        get
        {
            if (_isWorn)
            {
                return CourtyardTexts.TakeOff;
            }

            return CourtyardTexts.Wear;
        }
    }

    public bool IsSelected
    {
        get
        {
            return _isSelected;
        }

        internal set
        {
            Set(ref _isSelected, value);
        }
    }

    internal void Show(ItemDefinition item, string category, int count, bool isWorn)
    {
        string quantity = string.Empty;
        if (count > 1)
        {
            quantity = count.ToString(CultureInfo.InvariantCulture);
        }

        Set(ref _item, item);
        Set(ref _category, category);
        Set(ref _quantity, quantity);
        Set(ref _isWorn, isWorn);
    }

    internal void Clear()
    {
        Set(ref _item, null);
        Set(ref _quantity, string.Empty);
    }
}
