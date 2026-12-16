using Straylight.Framework.Texts;

namespace Straylight.Kits.Interface.Hud;

/// <summary>The HUD's small capitals.</summary>
public sealed class HudLabels
{
    public HudLabels(TextManager texts)
    {
        Tracked = texts.Get(in InterfaceTexts.Tracked);
    }

    public string Tracked { get; }
}
