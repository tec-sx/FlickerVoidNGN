using Straylight.Framework.Interface.UI;

namespace Straylight.Extensions.Interface.Debug;

/// <summary>What the interface shows and costs: its layers, markers and stages, how often it was drawn again and for how long, and its errors.</summary>
public sealed class InterfaceWindow : DebugWindow
{
    private readonly UIManager _ui;

    public InterfaceWindow(UIManager ui)
        : base("Interface", "Framework")
    {
        _ui = ui;
    }

    public override void Draw()
    {
        ref readonly UIStatistics statistics = ref _ui.Statistics;
        DebugText line = DebugText.Line;
        line.Add("Layers ").Add(statistics.Layers).Add(", markers ").Add(statistics.Markers).Add(", moved ").Add(statistics.MarkersMoved).Draw();
        line.Add("Stages ").Add(statistics.Stages).Add(", shown ").Add(statistics.StagesShown).Draw();
        line.Add("Update ").Add(statistics.UpdateMilliseconds, "0.00").Add(" ms").Draw();
        line.Add("Drawn again in ").Add(statistics.Redrawn).Add(" of ").Add(statistics.Drawn).Add(" frames, the last in ").Add(statistics.DrawMilliseconds, "0.00").Add(" ms").Draw();
        line.Add("Errors in its views and pages ").Add(statistics.Errors).Draw();
    }
}
