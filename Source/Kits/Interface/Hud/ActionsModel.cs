using System.ComponentModel;
using Straylight.Kits.Interface.Menus;

namespace Straylight.Kits.Interface.Hud;

/// <summary>The HUD's action area: what the player points at and its offers, and the key to the hub.</summary>
public sealed class ActionsModel : Model
{
    private static readonly PropertyChangedEventArgs PointingChanged = new PropertyChangedEventArgs(nameof(IsPointing));

    private bool _pointing;

    public PromptModel Prompt { get; } = new PromptModel();

    public KeyHint HubHint { get; } = new KeyHint();

    public bool IsPointing
    {
        get
        {
            return _pointing;
        }
    }

    internal void SetPointing(bool pointing)
    {
        Set(ref _pointing, pointing, PointingChanged);
    }
}
