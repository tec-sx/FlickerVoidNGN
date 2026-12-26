using Straylight.Framework;
using Straylight.Framework.Input;
using Straylight.Framework.Rules;
using Straylight.Framework.UI;

namespace Straylight.Kits.Interface;

/// <summary>
/// The interface kit's turn, before the UI and paused or not: opens the hub on its keys while no menu is open and only the world's
/// input context is held, and hides the HUD under a menu, its notes waiting. What the game put in the HUD the game updates.
/// </summary>
public sealed class InterfaceSystem : GameSystem
{
    private readonly InterfaceKit _kit;
    private readonly Game _game;
    private readonly Tag _worldContext;

    public InterfaceSystem(InterfaceKit kit, Game game)
        : base("interface kit")
    {
        _kit = kit;
        _game = game;
        RunsWhilePaused = true;
        if (game.Input is not null)
        {
            _worldContext = game.Input.Context;
        }
    }

    public override void Update(in FrameTime time)
    {
        UIManager? ui = _game.UI;
        if (ui is null || _kit.HudView is null)
        {
            return;
        }

        bool menuOpen = ui.Menus.IsAnyOpen;
        ActionManager? input = _game.Input;
        if (input is not null)
        {
            _kit.UpdateHints(input.Hints);
        }

        // Another context over the world's (a conversation) owns the keys: the hub waits until it is let go.
        if (!menuOpen && input is not null && input.Context == _worldContext)
        {
            if (input.WasPressed(_kit.HubInput))
            {
                _kit.OpenHubAt(_kit.HubKeyPage);
                menuOpen = true;
            }
            else if (input.WasPressed(_kit.BackInput))
            {
                _kit.OpenBackMenu();
                menuOpen = true;
            }
        }

        _kit.HudView.IsVisible = !menuOpen;
        ui.Notes.IsHeld = menuOpen;
    }
}
