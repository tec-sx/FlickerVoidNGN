using System.Collections.Generic;
using Straylight.Framework.Elements.Models;
using Straylight.Framework.Texts;
using Straylight.Framework.UI.Menus;

namespace Straylight.Kits.Interface.Menus;

/// <summary>What a menu's view shows (Menus/Menu.slview): the Framework's <see cref="Menu"/>, the word at the bar's left and the key hints of the bottom bar.</summary>
public sealed partial class MenuShell : ViewModel
{
    public MenuShell(MenuNode root, LocalizedText barLabel)
    {
        BarLabel = barLabel;
        Menu = new Menu(this, root);
    }

    public Menu Menu { get; }

    public LocalizedText BarLabel { get; }

    /// <summary>Whether the game's title picture lies behind it, as behind the title's; it is the view Title/Splash.slview.</summary>
    public bool ShowsSplash { get; set; }

    /// <summary>The key hints of the bottom bar.</summary>
    public List<KeyHint> Hints { get; } = new List<KeyHint>();
}
