using System.Collections.Generic;

using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Scenes;

namespace Straylight.Editor.Core.Settings;

/// <summary>The editor's Key bindings category: a section for each tool's bindings, in the order the tools added them.</summary>
public sealed class KeyBindingSettings : ISettingsProvider
{
    public const string Category = "Key bindings";

    public void AddTo(SettingsPages pages, EditorScene scene)
    {
        KeyBindings bindings = scene.Tools.Bindings;
        SettingsCategory category = pages.GetCategory(SettingsScope.Editor, Category, "Keyboard");
        category.Note = "Kept for you in the editor's layout file. Click a key, then press the new one; Escape keeps the old one.";
        category.AddReset(bindings.ResetAll);
        IReadOnlyList<string> sections = bindings.Sections;
        for (int index = 0; index < sections.Count; index++)
        {
            SettingsSection section = category.GetSection(sections[index]);
            List<KeyBinding> rows = bindings.GetSection(sections[index]);
            for (int row = 0; row < rows.Count; row++)
            {
                KeyBindingRowViewModel shown = new KeyBindingRowViewModel(bindings, rows[row]);
                section.Add(shown);
            }
        }
    }
}
