using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Inspector;
using Straylight.Framework.Presentation.Direction.Moods;

namespace Straylight.Editor.Core.Viewports;

/// <summary>
/// The look of the viewport: a field for every value of the lighting mood it draws the scene with, from the sun to the tonemapper,
/// in the mood's own order, edited in place in the mood's values by name, files such as the canvas picked among those of their kind;
/// <see cref="Edited"/> follows each edit.
/// </summary>
public sealed class ViewSettingsViewModel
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
    }

    public event Action? Edited;

    /// <summary>The mood's values by name, as a mood file holds them.</summary>
    public JsonObject Mood { get; }

    public IReadOnlyList<FieldViewModel> Fields { get; }

    private void RaiseEdited()
    {
        if (Edited is not null)
        {
            Edited();
        }
    }
}
