using System.Text.Json.Nodes;

using Entity = Straylight.Editor.Game.SceneEntity;

using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Core.Props;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Senses;
using Straylight.Editor.Core.Water;

namespace Straylight.Editor.Core.Inspector;

/// <summary>One component of the selected entity, with a field for each value its JSON holds (a transform's place, turn and scale always).</summary>
public sealed partial class ComponentViewModel : ObservableObject
{
    /// <summary>How many of its values a folded component says on its one line.</summary>
    private const int SummaryParts = 2;

    public ComponentViewModel(EditorScene scene, Entity entity, string component, FindContentFiles files)
    {
        Component = component;
        Body = this;
        Title = DisplayNames.FromIdentifier(component);
        Header = Title;
        Category = scene.GetCategory(component);
        Icon = ComponentChoices.GetIcon(component, Category);
        List<FieldViewModel> fields = [];
        if (component == "transform")
        {
            fields.Add(MakeField(scene, entity, component, "position", new JsonArray(0.0, 0.0, 0.0), files));
            fields.Add(MakeField(scene, entity, component, "rotation", new JsonArray(0.0, 0.0, 0.0, 1.0), files));
            fields.Add(MakeField(scene, entity, component, "scale", new JsonArray(1.0, 1.0, 1.0), files));
        }
        else
        {
            JsonObject? written = scene.GetShownComponent(entity, component);
            if (component == "camera" && written is not null)
            {
                // CameraKind writes only differences, and omits the inactive projection's setting.
                written["projection"] ??= "perspective";
                written["fieldOfView"] ??= 50.0;
                written["height"] ??= 10.0;
                written["near"] ??= 0.1;
                written["far"] ??= 200.0;
            }

            JsonFieldValue whole = new(scene, entity, component, [], written);
            if (whole.Type != typeof(JsonObject))
            {
                fields.Add(FieldFactory.Create(whole, files));
            }
            else if (component == "building")
            {
                Header = "Thickness";
                Building = new BuildingViewModel(scene, entity, whole, files, fields);
                Body = Building;
            }
            else if (component == WaterTool.RowKind)
            {
                Dictionary<string, FieldViewModel> named = new Dictionary<string, FieldViewModel>();
                foreach (JsonFieldValue child in whole.GetChildren())
                {
                    FieldViewModel field = FieldFactory.Create(child, files);
                    field.Unit = ComponentUnits.Find(component, child.Key);
                    named.Add(child.Key, field);
                }

                WaterViewModel water = WaterViewModel.Create(entity, named);
                fields.AddRange(water.Rows);
                Body = water;
            }
            else if (component == PropTools.RowKind)
            {
                Dictionary<string, FieldViewModel> named = new Dictionary<string, FieldViewModel>();
                foreach (JsonFieldValue child in whole.GetChildren())
                {
                    FieldViewModel field = FieldFactory.Create(child, files);
                    named.Add(child.Key, field);
                }

                PropViewModel prop = PropViewModel.Create(scene, entity, named);
                fields.AddRange(prop.Rows);
                Body = prop;
            }
            else if (component == "camera" || component == "follow" || component == "startCamera")
            {
                Dictionary<string, FieldViewModel> named = new Dictionary<string, FieldViewModel>();
                foreach (JsonFieldValue child in whole.GetChildren())
                {
                    if (component == "startCamera" && child.Key == "transition" && child.Type == typeof(JsonObject))
                    {
                        foreach (JsonFieldValue part in child.GetChildren())
                        {
                            FieldViewModel detail = FieldFactory.Create(part, files);
                            fields.Add(detail);
                            named.Add("transition." + part.Key, detail);
                        }

                        continue;
                    }

                    FieldViewModel field = FieldFactory.Create(child, files);
                    fields.Add(field);
                    string key = component == "startCamera" ? "root." + child.Key : child.Key;
                    named.Add(key, field);
                }

                if (component == "camera")
                {
                    LensViewModel? lens = LensViewModel.Create(named);
                    if (lens is not null)
                    {
                        Header = "Lens";
                        Body = lens;
                    }
                }
                else if (component == "follow")
                {
                    FollowViewModel? follow = FollowViewModel.Create(named);
                    if (follow is not null)
                    {
                        Body = follow;
                    }
                }
                else if (component == "startCamera")
                {
                    StartCameraViewModel? start = StartCameraViewModel.Create(named);
                    if (start is not null)
                    {
                        Header = "Start camera";
                        Body = start;
                    }
                }
            }
            else
            {
                Dictionary<string, FieldViewModel> named = new Dictionary<string, FieldViewModel>();
                foreach (JsonFieldValue child in whole.GetChildren())
                {
                    FieldViewModel field = FieldFactory.Create(child, files);
                    string? unit = ComponentUnits.Find(component, child.Key);
                    if (unit is not null)
                    {
                        field.Unit = unit;
                    }

                    fields.Add(field);
                    named.Add(child.Key, field);
                }

                object? drawn = null;
                if (component == SightShape.PerceiverKind)
                {
                    drawn = PerceiverViewModel.Create(scene, entity, named);
                }
                else if (component == SightShape.SensesKind)
                {
                    drawn = SensesViewModel.Create(named);
                }

                if (drawn is not null)
                {
                    Body = drawn;
                }
            }
        }

        Fields = fields;
    }

    /// <summary>The component's key in the scene file, such as <c>pointLight</c>.</summary>
    public string Component { get; }

    /// <summary>The transform stays: the viewport, picking and the gizmo need it.</summary>
    public bool CanRemove => Component != "transform";

    public string Title { get; }

    public string Header { get; }

    public object Body { get; }

    public BuildingViewModel? Building { get; }

    /// <summary>The module it comes from (Graphics, Physics, Camera), its place on the inspector's category rail.</summary>
    public string Category { get; }

    /// <summary>The name of its icon on its header.</summary>
    public string Icon { get; }

    public IReadOnlyList<FieldViewModel> Fields { get; }

    /// <summary>Whether its fields show; folded, its header says <see cref="Summary"/> instead.</summary>
    [ObservableProperty]
    public partial bool IsExpanded { get; set; } = true;

    /// <summary>What a folded component holds, on one line: its first values that say something (sight 8, hearing 12).</summary>
    public string Summary
    {
        get
        {
            LensViewModel? lens = Body as LensViewModel;
            if (lens is not null)
            {
                return lens.Summary;
            }

            FollowViewModel? follow = Body as FollowViewModel;
            if (follow is not null)
            {
                return follow.Target.Name;
            }

            StartCameraViewModel? start = Body as StartCameraViewModel;
            if (start is not null)
            {
                return start.Summary;
            }

            WaterViewModel? water = Body as WaterViewModel;
            if (water is not null)
            {
                return water.Summary;
            }

            PropViewModel? prop = Body as PropViewModel;
            if (prop is not null)
            {
                return prop.Summary;
            }

            PerceiverViewModel? perceiver = Body as PerceiverViewModel;
            if (perceiver is not null)
            {
                return perceiver.Summary;
            }

            SensesViewModel? senses = Body as SensesViewModel;
            if (senses is not null)
            {
                return senses.Summary;
            }

            List<string> parts = [];
            foreach (FieldViewModel shown in Fields)
            {
                string? part = Describe(shown);
                if (part is not null)
                {
                    parts.Add(part);
                }

                if (parts.Count == SummaryParts)
                {
                    break;
                }
            }

            return string.Join(", ", parts);
        }
    }

    partial void OnIsExpandedChanged(bool value) => OnPropertyChanged(nameof(Summary));

    private static FieldViewModel MakeField(EditorScene scene, Entity entity, string component, string key, JsonNode fallback, FindContentFiles files)
    {
        JsonFieldValue value = new(scene, entity, component, [key], fallback);
        return FieldFactory.Create(value, files);
    }

    internal static T? Take<T>(Dictionary<string, FieldViewModel> fields, string key, string? unit = null)
        where T : FieldViewModel
    {
        T? field = fields.GetValueOrDefault(key) as T;
        if (field is not null)
        {
            fields.Remove(key);
            field.Unit = unit;
        }

        return field;
    }

    /// <summary>A field in a few words, or null when it has nothing short to say (vectors, lists, switched off, empty).</summary>
    private static string? Describe(FieldViewModel field)
    {
        string label = field.Label.ToLowerInvariant();
        switch (field)
        {
            case NumberFieldViewModel number:
                string value = number.Value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
                return $"{label} {value}";
            case BoolFieldViewModel { Value: true }:
                return label;
            case TextFieldViewModel { Value.Length: > 0 } text:
                return text.Value;
            case EnumFieldViewModel { Value: { } choice }:
                return choice.ToString();
            case AssetFieldViewModel { Picker.Current: { } path }:
                return Path.GetFileNameWithoutExtension(path);
            default:
                return null;
        }
    }

    public void Refresh()
    {
        foreach (FieldViewModel field in Fields)
        {
            field.Refresh();
        }

        if (Building is not null)
        {
            Building.Refresh();
        }

        WaterViewModel? water = Body as WaterViewModel;
        if (water is not null)
        {
            water.Refresh();
        }

        PropViewModel? prop = Body as PropViewModel;
        if (prop is not null)
        {
            prop.Refresh();
        }

        PerceiverViewModel? perceiver = Body as PerceiverViewModel;
        if (perceiver is not null)
        {
            perceiver.Refresh();
        }
    }
}
