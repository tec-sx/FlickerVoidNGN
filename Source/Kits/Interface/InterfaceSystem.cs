using Straylight.Framework;
using Straylight.Framework.Interface.Input;
using Straylight.Framework.Interface.UI;
using Straylight.Framework.Rules;
using Straylight.Kits.Interface.Hud;

namespace Straylight.Kits.Interface;

/// <summary>
/// The interface kit's turn, before the UI and paused or not: opens the hub on its keys while no menu is open and only the world's
/// input context is held, hides the HUD under a
/// menu, and keeps the notes panel up to date. What the game put in the HUD the game updates. It makes nothing each frame.
/// </summary>
public sealed class InterfaceSystem : GameSystem
{
    private readonly InterfaceKit _kit;
    private readonly Game _game;
    private readonly Tag _worldContext;
    private bool _openOnNextFrame;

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
        HudShell? hud = _kit.Hud;
        if (ui is null || hud is null)
        {
            return;
        }

        bool menuOpen = ui.Menus.IsAnyOpen;
        ActionManager? input = _game.Input;
        if (!menuOpen && _openOnNextFrame)
        {
            _kit.OpenBackMenu();
            menuOpen = true;
        }

        _openOnNextFrame = false;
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
