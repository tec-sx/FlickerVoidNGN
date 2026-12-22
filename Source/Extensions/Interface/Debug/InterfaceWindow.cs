using Straylight.Framework.Interface.UI;
using Straylight.Framework.Texts;

namespace Straylight.Extensions.Interface.Debug;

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
        line.Add("Layers ").Add(statistics.Layers).Add(", markers ").Add(statistics.Markers).Add(", moved ").Add(statistics.MarkersMoved).End();
        line.Add("Stages ").Add(statistics.Stages).Add(", shown ").Add(statistics.StagesShown).End();
        line.Add("Update ").Add(statistics.UpdateMilliseconds, "0.00").Add(" ms").End();
        line.Add("Drawn again in ").Add(statistics.Redrawn).Add(" of ").Add(statistics.Drawn).Add(" frames, the last in ").Add(statistics.DrawMilliseconds, "0.00").Add(" ms").End();
        line.Add("Errors in its views and pages ").Add(statistics.Errors).End();
    }
}
