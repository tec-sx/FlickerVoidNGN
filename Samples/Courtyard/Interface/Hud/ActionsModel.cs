using System.ComponentModel;
using Straylight.Kits.Interface;

namespace Straylight.Samples.Courtyard.Interface.Hud;

/// <summary>The courtyard's part of the HUD's action bar (Views/Hud/PromptView.xaml): what the player points at and its offers, or the keys of driving.</summary>
public sealed class ActionsModel : Model
{
    private static readonly PropertyChangedEventArgs PointingChanged = new PropertyChangedEventArgs(nameof(IsPointing));

    private bool _pointing;

    public PromptModel Prompt { get; } = new PromptModel();

    public bool IsPointing
    {
        get
        {
            return _pointing;
        }
    }

    public void SetPointing(bool pointing)
    {
        Set(ref _pointing, pointing, PointingChanged);
    }
}
