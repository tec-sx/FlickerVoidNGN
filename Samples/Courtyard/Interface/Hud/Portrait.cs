using Straylight.Framework.Elements.Models;
using Straylight.Framework.Texts;
using Straylight.Framework.UI.Stages;

namespace Straylight.Samples.Courtyard.Interface.Hud;

/// <summary>A keeper turning on a stage in the HUD's top left panel (Hud/Portrait.slview).</summary>
public sealed partial class Portrait : ViewModel
{
    public readonly LocalizedText Name;
    public readonly Stage Stage;

    public Portrait(LocalizedText name, Stage stage)
    {
        Name = name;
        Stage = stage;
    }
}
