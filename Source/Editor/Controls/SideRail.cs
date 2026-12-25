using System;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Data.Converters;

namespace Straylight.Editor.Controls;

/// <summary>
/// The side tab rail every panel with categories uses (the Character tab, the Architect's Tool tab): a column of icons, one per
/// category, the chosen one washed with a bar at the panel's edge; <see cref="IconOf"/> and <see cref="NameOf"/> turn an item into
/// its icon and its tooltip. Put it in a <c>Border.rail</c> beside a <c>Border.railTitle</c> over the chosen category's cards.
/// </summary>
public sealed class SideRail : ListBox
{
    public static readonly StyledProperty<IValueConverter?> IconOfProperty = AvaloniaProperty.Register<SideRail, IValueConverter?>(nameof(IconOf));

    public static readonly StyledProperty<IValueConverter?> NameOfProperty = AvaloniaProperty.Register<SideRail, IValueConverter?>(nameof(NameOf));

    public SideRail()
    {
        Classes.Add("rail");
        ItemTemplate = new FuncDataTemplate<object>(BuildItem, true);
        ScrollViewer.SetVerticalScrollBarVisibility(this, Avalonia.Controls.Primitives.ScrollBarVisibility.Hidden);
    }

    public IValueConverter? IconOf
    {
        get { return GetValue(IconOfProperty); }
        set { SetValue(IconOfProperty, value); }
    }

    public IValueConverter? NameOf
    {
        get { return GetValue(NameOfProperty); }
        set { SetValue(NameOfProperty, value); }
    }

    protected override Type StyleKeyOverride
    {
        get { return typeof(ListBox); }
    }

    private Control BuildItem(object? item, INameScope scope)
    {
        PathIcon icon = new PathIcon();
        Binding data = new Binding(".");
        data.Converter = IconOf;
        icon.Bind(PathIcon.DataProperty, data);
        Binding tip = new Binding(".");
        tip.Converter = NameOf;
        icon.Bind(ToolTip.TipProperty, tip);
        return icon;
    }
}
