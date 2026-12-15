namespace Straylight.Framework.Interface.UI.Menus;

/// <summary>A menu opened or closed since the frame before.</summary>
public readonly struct MenuEvent
{
    public readonly Menu Menu;
    public readonly MenuEventType Type;

    public MenuEvent(Menu menu, MenuEventType type)
    {
        Menu = menu;
        Type = type;
    }
}
