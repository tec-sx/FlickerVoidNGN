using System.Numerics;
using System.Text.Json.Nodes;

using Entity = Straylight.Editor.Game.SceneEntity;

using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Core.Scenes;

namespace Straylight.Editor.Core.Inspector;

/// <summary>One component of the selected entity, with a field for each value its JSON holds (a transform's place, turn and scale always).</summary>
public sealed partial class ComponentViewModel : ObservableObject
{
    /// <summary>How many of its values a folded component says on its one line.</summary>
    private const int SummaryParts = 2;

    public ComponentViewModel(EditorScene scene, Entity entity, string component, FindContentFiles files)
    {
        Title = DisplayNames.FromIdentifier(component);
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
            JsonObject? written = scene.GetWrittenComponent(entity, component);
            JsonFieldValue whole = new(scene, entity, component, [], written);
            if (whole.Type == typeof(JsonObject))
            {
                foreach (JsonFieldValue child in whole.GetChildren())
                {
                    fields.Add(FieldFactory.Create(child, files));
                }
            }
            else
            {
                fields.Add(FieldFactory.Create(whole, files));
            }
        }

        Fields = fields;
        Component = component;
    }

    /// <summary>The component's key in the scene file, such as <c>pointLight</c>.</summary>
    public string Component { get; }

    /// <summary>The transform stays: the viewport, picking and the gizmo need it.</summary>
    public bool CanRemove => Component != "transform";

    public string Title { get; }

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
    }
}
