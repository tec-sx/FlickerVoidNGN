namespace Straylight.Framework.UI;

/// <summary>Where the interface's views lie over each other, lowest first; what a game shows by itself goes between.</summary>
public static class ViewOrders
{
    /// <summary>What stands over things in the world.</summary>
    public const int Markers = -100;

    public const int Hud = 0;

    /// <summary>The first menu open; each one opened over it is one higher.</summary>
    public const int Menus = 1000;
}
