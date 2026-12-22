using System.ComponentModel;
using Straylight.Framework.Interface.UI;
using Straylight.Kits.Interface;
using Straylight.Kits.Inventory.Items;

namespace Straylight.Samples.Courtyard.Interface.Pages;

/// <summary>A cell of the ITEMS grid: a carried stack's picture or name and how many, or nothing; Enter on it uses the item.</summary>
public sealed class ItemCell : Model
{
    private static readonly PropertyChangedEventArgs PictureChanged = new PropertyChangedEventArgs(nameof(Picture));
    private static readonly PropertyChangedEventArgs NameChanged = new PropertyChangedEventArgs(nameof(Name));
    private static readonly PropertyChangedEventArgs QuantityChanged = new PropertyChangedEventArgs(nameof(Quantity));
    private static readonly PropertyChangedEventArgs SelectedChanged = new PropertyChangedEventArgs(nameof(IsSelected));
    private static readonly PropertyChangedEventArgs EmptyChanged = new PropertyChangedEventArgs(nameof(IsEmpty));

    private readonly ItemsContent _page;
    private ItemDefinition? _item;
    private string _picture = string.Empty;
    private string _name = string.Empty;
    private string _quantity = string.Empty;
    private bool _selected;
    private bool _empty = true;

    public ItemCell(ItemsContent page)
    {
        _page = page;
        ActCommand = new UICommand(Act);
    }

    public ItemDefinition? Item
    {
        get
        {
            return _item;
        }
    }

    public string Picture
    {
        get
        {
            return _picture;
        }
    }

    public string Name
    {
        get
        {
            return _name;
        }
    }

    public string Quantity
    {
        get
        {
            return _quantity;
        }
    }

    public bool IsEmpty
    {
        get
        {
            return _empty;
        }
    }

    public bool IsSelected
    {
        get
        {
            return _selected;
        }

        set
        {
            if (value && !_selected)
            {
                _page.Select(this);
            }
        }
    }

    public UICommand ActCommand { get; }

    internal void Show(ItemDefinition? item, string name, int count)
    {
        _item = item;
        string picture = string.Empty;
        string quantity = string.Empty;
        if (item is not null)
        {
            if (item.Icon is not null)
            {
                picture = item.Icon;
            }

            if (count > 1)
            {
                quantity = count.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
        }

        Set(ref _picture, picture, PictureChanged);
        Set(ref _name, name, NameChanged);
        Set(ref _quantity, quantity, QuantityChanged);
        Set(ref _empty, item is null, EmptyChanged);
    }

    internal void SetSelected(bool selected)
    {
        Set(ref _selected, selected, SelectedChanged);
    }

    private void Act()
    {
        _page.Select(this);
        _page.UseSelected();
    }
}
