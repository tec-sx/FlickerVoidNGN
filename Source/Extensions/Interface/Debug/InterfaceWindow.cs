using System.Globalization;
using Hexa.NET.ImGui;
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
        ImGui.TextUnformatted("Layers " + statistics.Layers + ", markers " + statistics.Markers + ", moved " + statistics.MarkersMoved);
        ImGui.TextUnformatted("Stages " + statistics.Stages + ", shown " + statistics.StagesShown);
        ImGui.TextUnformatted("Update " + statistics.UpdateMilliseconds.ToString("0.00", CultureInfo.InvariantCulture) + " ms");
        ImGui.TextUnformatted("Drawn again in " + statistics.Redrawn + " of " + statistics.Drawn + " frames, the last in " + statistics.DrawMilliseconds.ToString("0.00", CultureInfo.InvariantCulture) + " ms");
        ImGui.TextUnformatted("Errors in its views and pages " + statistics.Errors);
    }
}
