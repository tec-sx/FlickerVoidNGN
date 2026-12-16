using Straylight.Framework;
using Straylight.Framework.Interface.Input;
using Straylight.Framework.Interface.UI;
using Straylight.Kits.Interface.Hud;

namespace Straylight.Kits.Interface;

/// <summary>
/// The interface kit's turn, before the UI and paused or not: opens the hub on its keys while no menu is open, hides the HUD under a
/// menu, and keeps the notes panel up to date. What the game put in the HUD the game updates. It makes nothing each frame.
/// </summary>
public sealed class InterfaceSystem : GameSystem
{
    private readonly InterfaceKit _kit;
    private readonly Game _game;
    private bool _openOnNextFrame;

    public InterfaceSystem(InterfaceKit kit, Game game)
        : base("interface kit")
    {
        _kit = kit;
        _game = game;
        RunsWhilePaused = true;
    }

    public override void Update(in FrameTime time)
    {
        UIManager? ui = _game.UI;
        HudShell? hud = _kit.Hud;
        if (ui is null || hud is null)
        {
            return;
        }

        bool menuOpen = ui.Menus.IsAnyOpen;
        ActionManager? input = _game.Input;
        if (!menuOpen && _openOnNextFrame)
        {
            _kit.OpenHub();
            menuOpen = true;
        }

        _openOnNextFrame = false;
        if (!menuOpen && input is not null)
        {
            if (input.WasPressed(_kit.HubInput))
            {
                _kit.OpenHubAt(_kit.HubKeyPage);
                menuOpen = true;
            }
            else if (input.WasPressed(_kit.BackInput))
            {
                // The menus read Back later in this frame, so a hub opened now would close at once.
                _openOnNextFrame = true;
            }
        }

        if (_kit.HudView is not null)
        {
            _kit.HudView.IsVisible = !menuOpen;
        }

        ui.Hud.IsVisible = !menuOpen;
        if (!menuOpen)
        {
            hud.UpdateNotes();
        }
    }
}
