using System.Numerics;
using Hexa.NET.ImGui;
using Straylight.Framework.Elements;
using Straylight.Framework.Elements.Inspection;
using Straylight.Framework.Elements.Styles;
using Straylight.Framework.Texts;
using Straylight.Framework.UI;

namespace Straylight.Extensions.Debug;

/// <summary>
/// Points at what the game's views show and tells why it looks so: its tag and where that stands, its size, what its model gives it, and
/// the rules that speak of it, the last word first, each a click away in the file that says it. While it picks, a click chooses.
/// </summary>
public sealed class InspectorWindow : DebugWindow
{
    private static readonly Vector4 Quiet = new Vector4(0.55f, 0.55f, 0.55f, 1);
    private static readonly Vector4 Name = new Vector4(1, 0.86f, 0.4f, 1);
    private static readonly Vector4 Value = new Vector4(0.6f, 0.85f, 1, 1);

    private const uint Outline = 0xFF40DCFF;
    private const uint Shade = 0x3040DCFF;

    // The states that can be held, one by one.
    private static readonly ElementStates[] States = new ElementStates[]
    {
        ElementStates.Hover, ElementStates.Pressed, ElementStates.Focus, ElementStates.Checked, ElementStates.Disabled,
    };

    private static readonly string[] StateNames = new string[] { ":hover", ":pressed", ":focus", ":checked", ":disabled" };

    private readonly UIManager _ui;
    private readonly SourceOpener _opener;
    private readonly DebugText _size = new DebugText();
    private ViewScreen? _screen;
    private ViewInspector? _inspector;

    public InspectorWindow(UIManager ui, SourceOpener opener)
        : base("Inspector", "Views")
    {
        _ui = ui;
        _opener = opener;
        FirstSize = new Vector2(520, 640);
        FirstPlace = new Vector2(-540, 40);
    }

    /// <summary>Has the next click choose what lies under the pointer: until then no click is the views'.</summary>
    public void Pick()
    {
        TakesMouse = true;
    }

    public override void Draw()
    {
        if (_screen != _ui.Shown)
        {
            _screen = _ui.Shown;
            _inspector = new ViewInspector(_screen);
        }

        ViewsWindow.TakeRoom(_ui.Preview);
        ViewInspector inspector = _inspector!;
        if (TakesMouse)
        {
            Follow(inspector);
        }

        inspector.Update();
        string pick = "Pick";
        if (TakesMouse)
        {
            pick = "Click what you want to know of";
        }

        if (ImGui.Button(pick))
        {
            TakesMouse = !TakesMouse;
        }

        ElementReport? report = inspector.Report;
        if (report is null)
        {
            return;
        }

        DrawBox(inspector, report);
        DrawAround(inspector, report);
        ImGui.TextColored(Name, report.Name);
        for (int i = 0; i < report.Tags.Count; i++)
        {
            ReportLine tag = report.Tags[i];
            ImGui.PushID(i);
            ImGui.TextUnformatted(tag.Name);
            ImGui.SameLine();
            PlaceLink.Draw(_ui, _opener, tag.Path, tag.Line);
            ImGui.PopID();
        }

        _size.CutTo();
        _size.Add("At ").Add(report.Position.X, "0.#").Add(", ").Add(report.Position.Y, "0.#");
        _size.Add("   size ").Add(report.Size.X, "0.#").Add(" x ").Add(report.Size.Y, "0.#").Add("   ").Add(report.StateNames);
        ImGui.TextUnformatted(_size.Bytes);
        DrawStates(inspector);
        DrawReadings(report);
        DrawRules(report);
    }

    // Until the click, the box goes with the pointer; over this page there is nothing of the views to choose.
    private void Follow(ViewInspector inspector)
    {
        if (ImGui.GetIO().WantCaptureMouse)
        {
            return;
        }

        inspector.Choose(ImGui.GetMousePos() - FindCorner());
        if (ImGui.IsMouseClicked(ImGuiMouseButton.Left))
        {
            TakesMouse = false;
        }
    }

    private Vector2 FindCorner()
    {
        if (_ui.Preview.IsOn)
        {
            return _ui.Preview.Corner;
        }

        return Vector2.Zero;
    }

    private void DrawBox(ViewInspector inspector, ElementReport report)
    {
        Vector2 least;
        Vector2 most;
        if (!inspector.TryGetBounds(out least, out most))
        {
            return;
        }

        Vector2 corner = FindCorner();
        ImDrawListPtr list = ImGui.GetBackgroundDrawList();
        list.AddRectFilled(least + corner, most + corner, Shade);
        list.AddRect(least + corner, most + corner, Outline, 0, 0, 1.5f);
        list.AddText(new Vector2(least.X, most.Y + 2) + corner, Outline, report.Name);
    }

    // The outermost first, as a path is written; a click goes out to one.
    private static void DrawAround(ViewInspector inspector, ElementReport report)
    {
        float end = ImGui.GetCursorScreenPos().X + ImGui.GetContentRegionAvail().X;
        for (int i = report.Around.Count - 1; i >= 0; i--)
        {
            ImGui.PushID(i);
            bool isChosen = ImGui.SmallButton(report.Around[i]);
            ImGui.PopID();
            if (isChosen)
            {
                inspector.GoOut(i);
            }

            if (i > 0 && ImGui.GetItemRectMax().X + ImGui.CalcTextSize(report.Around[i - 1]).X + 20 < end)
            {
                ImGui.SameLine();
            }
        }
    }

    private static void DrawStates(ViewInspector inspector)
    {
        for (int i = 0; i < States.Length; i++)
        {
            bool isHeld = (inspector.Held & States[i]) != 0;
            if (i > 0)
            {
                ImGui.SameLine();
            }

            if (ImGui.Checkbox(StateNames[i], ref isHeld))
            {
                inspector.Held ^= States[i];
            }
        }
    }

    private void DrawReadings(ElementReport report)
    {
        if (report.Readings.Count == 0)
        {
            return;
        }

        ImGui.SeparatorText("From its model"u8);
        for (int i = 0; i < report.Readings.Count; i++)
        {
            ReportLine reading = report.Readings[i];
            ImGui.PushID(i);
            ImGui.TextUnformatted(reading.Name);
            ImGui.SameLine();
            ImGui.TextColored(Value, reading.Value);
            ImGui.SameLine();
            PlaceLink.Draw(_ui, _opener, reading.Path, reading.Line);
            ImGui.PopID();
        }
    }

    private void DrawRules(ElementReport report)
    {
        ImGui.SeparatorText("Its rules, the last word first"u8);
        for (int i = 0; i < report.Rules.Count; i++)
        {
            ReportRule rule = report.Rules[i];
            ImGui.PushID(1000 + i);
            Vector4 color = Name;
            if (!rule.Holds)
            {
                color = Quiet;
            }

            ImGui.TextColored(color, rule.Name);
            ImGui.SameLine();
            PlaceLink.Draw(_ui, _opener, rule.Path, rule.Line);
            ImGui.Indent();
            for (int line = 0; line < rule.Lines.Count; line++)
            {
                DrawLine(rule.Lines[line], rule.Holds);
            }

            ImGui.Unindent();
            ImGui.PopID();
        }
    }

    // What says nothing now is struck out.
    private void DrawLine(in ReportLine line, bool holds)
    {
        bool isSaid = holds && !line.IsOverruled;
        if (!isSaid)
        {
            ImGui.PushStyleColor(ImGuiCol.Text, Quiet);
        }

        ImGui.TextUnformatted(line.Name);
        Vector2 least = ImGui.GetItemRectMin();
        ImGui.SameLine();
        if (isSaid)
        {
            ImGui.TextColored(Value, line.Value);
        }
        else
        {
            ImGui.TextUnformatted(line.Value);
            ImGui.PopStyleColor();
        }

        if (ImGui.IsItemClicked())
        {
            string? source = _ui.FindSource(line.Path);
            if (source is not null)
            {
                _opener.Open(source, line.Line);
            }
        }

        if (line.IsOverruled)
        {
            Vector2 most = ImGui.GetItemRectMax();
            float middle = (least.Y + most.Y) / 2;
            ImGui.GetWindowDrawList().AddLine(new Vector2(least.X, middle), new Vector2(most.X, middle), ImGui.GetColorU32(Quiet), 1);
        }
    }
}
