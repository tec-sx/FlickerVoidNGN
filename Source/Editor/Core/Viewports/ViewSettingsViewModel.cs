using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;

using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Core.Inspector;
using Straylight.Framework.Presentation.Direction.Moods;

namespace Straylight.Editor.Core.Viewports;

/// <summary>The base mood's fields in canonical order and a searchable, grouped presentation of the same editors.</summary>
public sealed partial class ViewSettingsViewModel : ObservableObject
{
    /// <param name="sparse">True for the default mood, which keeps only the values that differ from the Engine's defaults.</param>
    public ViewSettingsViewModel(JsonObject mood, bool sparse, FindContentFiles? files)
    {
        Mood = mood;
        List<FieldViewModel> fields = new List<FieldViewModel>();
        for (int value = 0; value < MoodValues.Count; value++)
        {
            MoodValueProperty property = new MoodValueProperty(mood, value, sparse, RaiseEdited);
            FieldViewModel field = FieldFactory.Create(property, files);
            fields.Add(field);
        }

        Fields = fields;
        Groups = MakeGroups();
        UpdateSummaries();
    }

    public event Action? Edited;

    /// <summary>The mood's values by name, as a mood file holds them.</summary>
    public JsonObject Mood { get; }

    public IReadOnlyList<FieldViewModel> Fields { get; }

    public IReadOnlyList<ViewSettingsGroup> Groups { get; }

    [ObservableProperty]
    public partial string? SearchText { get; set; } = "";

    [ObservableProperty]
    public partial bool HasMatches { get; private set; } = true;

    partial void OnSearchTextChanged(string? value)
    {
        string text = value ?? "";
        string[] terms = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        bool showChannels = false;
        foreach (string term in terms)
        {
            if (term.Equals("rgb", StringComparison.OrdinalIgnoreCase) || term.Equals("red", StringComparison.OrdinalIgnoreCase) ||
                term.Equals("green", StringComparison.OrdinalIgnoreCase) || term.Equals("blue", StringComparison.OrdinalIgnoreCase))
            {
                showChannels = true;
                break;
            }
        }

        bool found = false;
        foreach (ViewSettingsGroup group in Groups)
        {
            group.Filter(terms, showChannels);
            found |= group.IsVisible;
        }

        HasMatches = found;
    }

    internal void RestoreBrowsing(ViewSettingsViewModel previous)
    {
        for (int index = 0; index < Groups.Count; index++)
        {
            Groups[index].RestoreFold(previous.Groups[index]);
        }

        SearchText = previous.SearchText;
    }

    internal void Reveal(FieldViewModel field)
    {
        SearchText = "";
        foreach (ViewSettingsGroup group in Groups)
        {
            if (group.Reveal(field))
            {
                break;
            }
        }
    }

    private void RaiseEdited()
    {
        UpdateSummaries();
        if (Edited is not null)
        {
            Edited();
        }
    }
}
