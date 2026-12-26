using Straylight.Framework.Elements.Models;

namespace Straylight.Samples.Courtyard.Interface.Hud;

/// <summary>The courtyard's part of the HUD's action bar (Hud/Prompt.slview): what the player points at and its offers, or the keys of driving.</summary>
public sealed partial class ActionsModel : ViewModel
{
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
        Set(ref _pointing, pointing);
    }
}
