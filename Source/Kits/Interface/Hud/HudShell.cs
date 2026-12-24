using System;
using Straylight.Framework.Elements.Models;
using Straylight.Framework.UI.Notes;
using Straylight.Kits.Interface.Menus;

namespace Straylight.Kits.Interface.Hud;

/// <summary>
/// What the HUD's frame (Hud/Hud.slview) shows: the places the game fills with view models of its own, each shown by the view made for
/// it, the latest notes under the top right panel and the key to the hub. A place with nothing in it is not drawn.
/// </summary>
public sealed partial class HudShell : ViewModel
{
    private readonly ViewModel?[] _parts = new ViewModel?[Enum.GetValues<HudPartType>().Length];

    public HudShell(NoteQueue notes, KeyHint hubHint)
    {
        Notes = notes;
        HubHint = hubHint;
    }

    /// <summary>A strip along the top.</summary>
    public ViewModel? Top
    {
        get
        {
            return _parts[(int)HudPartType.Top];
        }
    }

    /// <summary>A panel at the top left, such as the player's portrait and how they are.</summary>
    public ViewModel? TopLeft
    {
        get
        {
            return _parts[(int)HudPartType.TopLeft];
        }
    }

    /// <summary>What lies over the notes.</summary>
    public ViewModel? TopRight
    {
        get
        {
            return _parts[(int)HudPartType.TopRight];
        }
    }

    /// <summary>The action bar.</summary>
    public ViewModel? Bottom
    {
        get
        {
            return _parts[(int)HudPartType.Bottom];
        }
    }

    /// <summary>A panel over the action bar at the right, such as a vehicle's speed.</summary>
    public ViewModel? BottomRight
    {
        get
        {
            return _parts[(int)HudPartType.BottomRight];
        }
    }

    public NoteQueue Notes { get; }

    public KeyHint HubHint { get; }

    /// <summary>Puts the game's view model in one of the places; null empties it.</summary>
    public void Set(HudPartType part, ViewModel? model)
    {
        Set(ref _parts[(int)part], model);
    }

    public ViewModel? Get(HudPartType part)
    {
        return _parts[(int)part];
    }
}
