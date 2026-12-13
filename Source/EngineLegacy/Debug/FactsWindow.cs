using FlickerVoid.EngineLegacy.Gameplay.Facts;
using FlickerVoid.EngineLegacy.Gameplay.Tags;

using Hexa.NET.ImGui;

namespace FlickerVoid.EngineLegacy.Debug;

/// <summary>
/// Lists the game's facts under their roots (the app's state under <c>App</c>, the story's under the rest), each with its value to
/// change or remove, and a filter on their names; a new fact is added by name and value.
/// </summary>
public sealed class FactsWindow : DebugWindow
{
    private readonly IFactDatabase _facts;
    private string _filter = string.Empty;
    private string _newName = string.Empty;
    private int _newValue = 1;

    public FactsWindow(IFactDatabase facts)
        : base("Facts", "Engine")
    {
        _facts = facts;
    }

    /// <summary>The facts whose names hold the filter (ignoring case), grouped by their first name and sorted, with the app's first.</summary>
    public static IReadOnlyList<FactGroup> Group(IReadOnlyDictionary<Tag, int> facts, string filter)
    {
        SortedDictionary<string, List<KeyValuePair<Tag, int>>> roots = new(StringComparer.OrdinalIgnoreCase);
        foreach (KeyValuePair<Tag, int> fact in facts)
        {
            string name = fact.Key.Name;
            if (filter.Length > 0 && !name.Contains(filter, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            int dot = name.IndexOf('.', StringComparison.Ordinal);
            string root = dot < 0 ? name : name[..dot];
            if (!roots.TryGetValue(root, out List<KeyValuePair<Tag, int>>? list))
            {
                list = [];
                roots[root] = list;
            }

            list.Add(fact);
        }

        List<FactGroup> groups = [];
        foreach ((string root, List<KeyValuePair<Tag, int>> list) in roots)
        {
            list.Sort(static (first, second) => string.Compare(first.Key.Name, second.Key.Name, StringComparison.OrdinalIgnoreCase));
            FactGroup group = new(root, list);
            if (string.Equals(root, AppFacts.Root.Name, StringComparison.OrdinalIgnoreCase))
            {
                groups.Insert(0, group);
            }
            else
            {
                groups.Add(group);
            }
        }

        return groups;
    }

    public override void Render()
    {
        ImGui.InputText("Filter", ref _filter, 128);
        ImGui.Separator();
        Dictionary<Tag, int> snapshot = new(_facts.AllFacts);
        foreach ((string root, IReadOnlyList<KeyValuePair<Tag, int>> facts) in Group(snapshot, _filter))
        {
            if (!ImGui.CollapsingHeader($"{root} ({facts.Count})", ImGuiTreeNodeFlags.DefaultOpen))
            {
                continue;
            }

            foreach ((Tag tag, int value) in facts)
            {
                RenderFact(tag, value);
            }
        }

        ImGui.Separator();
        ImGui.InputText("Name", ref _newName, 128);
        ImGui.InputInt("Value", ref _newValue);
        if (ImGui.Button("Set") && _newName.Length > 0)
        {
            _facts.SetFact(new Tag(_newName), _newValue);
        }
    }

    private void RenderFact(Tag tag, int value)
    {
        ImGui.PushID(tag.Name);
        int edited = value;
        ImGui.SetNextItemWidth(120);
        if (ImGui.InputInt("##value", ref edited) && edited != value)
        {
            _facts.SetFact(tag, edited);
        }

        ImGui.SameLine();
        if (ImGui.SmallButton("x"))
        {
            _facts.RemoveFact(tag);
        }

        ImGui.SameLine();
        string? valueName = _facts.GetFactValueName(tag);
        if (valueName is null)
        {
            ImGui.TextUnformatted(tag.Name);
        }
        else
        {
            ImGui.TextUnformatted($"{tag.Name}  ({valueName})");
        }

        ImGui.PopID();
    }

    /// <summary>The facts under one root name, sorted by name.</summary>
    public readonly record struct FactGroup(string Root, IReadOnlyList<KeyValuePair<Tag, int>> Facts);
}
