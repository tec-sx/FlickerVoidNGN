using Straylight.Framework.Elements.Models;
using Straylight.Framework.Texts;

namespace Straylight.Samples.Courtyard.Interface.Hud;

/// <summary>The name over the bell in the yard (Hud/BellMarker.slview).</summary>
public sealed partial class BellMarker : ViewModel
{
    public readonly LocalizedText Name;

    public BellMarker(LocalizedText name)
    {
        Name = name;
    }
}
