using Straylight.Framework.Texts;
using Straylight.Framework.UI;

namespace Straylight.Extensions.Debug;

/// <summary>What the interface shows and costs: its layers, markers and stages, how often it was drawn again and for how long, and its errors.</summary>
public sealed class InterfaceWindow : TextWindow
{
    private readonly UIManager _ui;

    public InterfaceWindow(UIManager ui)
        : base("Interface", "Framework")
    {
        _ui = ui;
    }

    protected override void Write(DebugText line)
    {
        ref readonly UIStatistics statistics = ref _ui.Statistics;
        line.Add("Views ").Add(statistics.Views).Add(", markers ").Add(statistics.Markers).Add(", moved ").Add(statistics.MarkersMoved).End();
        line.Add("Stages ").Add(statistics.Stages).Add(", shown ").Add(statistics.StagesShown).End();
        line.Add("Screens in the world ").Add(statistics.Screens).Add(", seen ").Add(statistics.ScreensUpdated).Add(", drawn again ").Add(statistics.ScreensDrawn).End();
        line.Add("Update ").Add(statistics.UpdateMilliseconds, "0.00").Add(" ms").End();
        line.Add("Drawn again in ").Add(statistics.Redrawn).Add(" of ").Add(statistics.Drawn).Add(" frames, the last in ").Add(statistics.DrawMilliseconds, "0.00").Add(" ms").End();
        line.Add("Problems with its views and models ").Add(statistics.Problems).End();
    }
}
