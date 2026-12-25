using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Hexa.NET.ImGui;
using Straylight.Engine.Services.Configuration;
using Straylight.Framework;
using Straylight.Framework.Elements.Models;
using Straylight.Framework.Elements.Samples;
using Straylight.Framework.Texts;
using Straylight.Framework.UI;
using Straylight.Framework.UI.Preview;

namespace Straylight.Extensions.Debug;

/// <summary>
/// Lists the game's views and shows the one picked in place of its interface, with its sample: on other screens, in the player's sizes,
/// in the languages there are or with longer words, and with other values than its sample's.
/// </summary>
public sealed class ViewsWindow : DebugWindow
{
    private const int NameLength = 64;

    private static readonly string[] ScreenNames = new string[]
    {
        "The window", "1024 x 768 (4:3)", "1280 x 720", "1920 x 1080", "2560 x 1080 (21:9)", "3840 x 2160", "3840 x 2400 (16:10)",
    };

    private static readonly Vector2[] ScreenSizes = new Vector2[]
    {
        Vector2.Zero,
        new Vector2(1024, 768),
        new Vector2(1280, 720),
        new Vector2(1920, 1080),
        new Vector2(2560, 1080),
        new Vector2(3840, 2160),
        new Vector2(3840, 2400),
    };

    private readonly UIManager _ui;
    private readonly ViewPreview _preview;
    private readonly TextManager _texts;
    private readonly ConfigVariable _culture;
    private readonly DebugText _told = new DebugText();
    private string _filter = string.Empty;
    private int _kept = -1;

    public ViewsWindow(Game game, UIManager ui)
        : base("Views", "Views")
    {
        _ui = ui;
        _preview = ui.Preview;
        _texts = game.Texts;
        _culture = game.Engine.Configuration.FindVariable(TextManager.CultureVariable)!;
        FirstSize = new Vector2(520, 620);
        FirstPlace = new Vector2(20, 40);
        ui.Preview.FindViews();
    }

    /// <summary>The view has the whole window until this frame's page takes of it.</summary>
    public override void Update()
    {
        _preview.Uncover();
    }

    public override void Draw()
    {
        TakeRoom(_preview);
        ImGui.BeginChild("list"u8, new Vector2(ImGui.GetContentRegionAvail().X * 0.42f, 0), ImGuiChildFlags.ResizeX | ImGuiChildFlags.Borders);
        DrawList();
        ImGui.EndChild();
        ImGui.SameLine();
        ImGui.BeginChild("view"u8);
        if (_preview.IsOn)
        {
            DrawChoices();
            DrawValues();
        }
        else
        {
            DrawKeep();
        }

        ImGui.EndChild();
    }

    /// <summary>Has the view shown by itself keep off the window being drawn and the page's bar.</summary>
    internal static void TakeRoom(ViewPreview preview)
    {
        Vector2 at = ImGui.GetWindowPos();
        Vector2 size = ImGui.GetWindowSize();
        float width = ImGui.GetIO().DisplaySize.X;
        float bar = ImGui.GetFrameHeight();
        preview.KeepOff(at, size, width, bar);
    }

    private void DrawList()
    {
        ImGui.SetNextItemWidth(-1);
        ImGui.InputTextWithHint("##filter"u8, "Find"u8, ref _filter, NameLength);
        string? folder = null;
        bool isOpen = true;
        List<string> views = _preview.Views;
        for (int i = 0; i < views.Count; i++)
        {
            string view = views[i];
            if (!view.Contains(_filter, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            int slash = view.LastIndexOf('/');
            string around = view.Substring(0, slash + 1);
            if (around != folder)
            {
                folder = around;
                isOpen = around.Length == 0 || ImGui.CollapsingHeader(around, ImGuiTreeNodeFlags.DefaultOpen);
            }

            if (isOpen && ImGui.Selectable(view.Substring(slash + 1, view.LastIndexOf('.') - slash - 1), view == _preview.Path))
            {
                _preview.Show(view);
            }
        }
    }

    private void DrawKeep()
    {
        ImGui.TextWrapped("Pick a view to show it by itself, with the values of its sample, the .slsample file beside it."u8);
        if (ImGui.Button("Keep what shows as samples"u8))
        {
            _kept = _preview.KeepSamples(_ui.Screen);
        }

        ImGui.SetItemTooltip("Writes a sample beside each view the game shows now that has none, with the values its models have."u8);
        if (_kept >= 0)
        {
            _told.CutTo();
            _told.Add(_kept).Add(" written");
            ImGui.TextUnformatted(_told.Bytes);
        }
    }

    private void DrawChoices()
    {
        if (ImGui.Button("Show again"u8) && _preview.Path is not null)
        {
            _preview.Show(_preview.Path);
        }

        ImGui.SameLine();
        if (ImGui.Button("Back to the game"u8))
        {
            _preview.Close();
            return;
        }

        int screen = Math.Max(Array.IndexOf(ScreenSizes, _preview.Display), 0);
        if (ImGui.Combo("Screen", ref screen, ScreenNames, ScreenNames.Length))
        {
            _preview.Display = ScreenSizes[screen];
        }

        ImGui.SliderFloat("Size"u8, ref _preview.Size, 0.5f, 2, "%.2f"u8);
        ImGui.Checkbox("Behind it"u8, ref _preview.HasBackdrop);
        if (_preview.HasBackdrop)
        {
            ImGui.SameLine();
            Vector3 color = new Vector3(_preview.Backdrop.X, _preview.Backdrop.Y, _preview.Backdrop.Z);
            if (ImGui.ColorEdit3("##backdrop", ref color, ImGuiColorEditFlags.Float | ImGuiColorEditFlags.NoInputs))
            {
                _preview.Backdrop = new Vector4(color, 1);
            }
        }

        string[] cultures = _texts.GetCultures();
        if (cultures.Length > 0 && ImGui.BeginCombo("Language"u8, _texts.Culture))
        {
            for (int i = 0; i < cultures.Length; i++)
            {
                if (ImGui.Selectable(cultures[i], cultures[i] == _texts.Culture))
                {
                    _culture.Set(cultures[i]);
                }
            }

            ImGui.EndCombo();
        }

        bool isLong = _ui.Views.HasLongTexts;
        if (ImGui.Checkbox("Longer words"u8, ref isLong))
        {
            _ui.Views.HasLongTexts = isLong;
        }

        ImGui.SetItemTooltip("Every text with a key a third longer, as in another language."u8);
        if (_preview.Samples.Ran is not null)
        {
            _told.CutTo();
            _told.Add("Ran ").Add(_preview.Samples.Ran).Add(" (").Add(_preview.Samples.Runs).Add(")");
            ImGui.TextUnformatted(_told.Bytes);
        }
    }

    private void DrawValues()
    {
        SampleModel? sample = _preview.Sample;
        if (sample is null)
        {
            return;
        }

        ImGui.SeparatorText("What it shows"u8);
        DrawModel(sample, 0);
    }

    // The depth ends a model that lies in itself, as one a list's item is chosen in.
    private static void DrawModel(SampleModel model, int depth)
    {
        ViewProperty[] properties = model.ModelType.Properties;
        for (int i = 0; i < properties.Length && depth < 6; i++)
        {
            string name = properties[i].Name;
            ViewValue value = model.Get(i);
            switch (value.Type)
            {
                case ViewValueType.Switch:
                    bool isOn = value.Number != 0;
                    if (ImGui.Checkbox(name, ref isOn))
                    {
                        value.Set(isOn);
                        model.Set(i, value);
                    }

                    break;
                case ViewValueType.Number:
                    float number = (float)value.Number;
                    float step = MathF.Max(MathF.Abs(number) * 0.01f, 0.01f);
                    if (ImGui.DragFloat(name, ref number, step, "%g"u8))
                    {
                        value.Set((double)number);
                        model.Set(i, value);
                    }

                    break;
                case ViewValueType.Text:
                    string words = (string)value.Object!;
                    if (ImGui.InputText(name, ref words, NameLength * 8))
                    {
                        value.Set(words);
                        model.Set(i, value);
                    }

                    break;
                case ViewValueType.Model:
                    DrawInner(name, value.Object, depth);
                    break;
                case ViewValueType.List:
                    DrawItems(name, value.Object as IReadOnlyList<ViewModel>, depth);
                    break;
            }
        }
    }

    private static void DrawInner(string name, object? given, int depth)
    {
        SampleModel? model = given as SampleModel;
        if (model is not null && ImGui.TreeNode(name))
        {
            DrawModel(model, depth + 1);
            ImGui.TreePop();
        }
    }

    private static void DrawItems(string name, IReadOnlyList<ViewModel>? items, int depth)
    {
        if (items is null || !ImGui.TreeNode(name))
        {
            return;
        }

        for (int i = 0; i < items.Count; i++)
        {
            string place = i.ToString(CultureInfo.InvariantCulture);
            DrawInner(place, items[i], depth);
        }

        ImGui.TreePop();
    }
}
