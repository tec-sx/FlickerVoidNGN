using System;
using System.Collections.Generic;

using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Settings;
using Straylight.Editor.Core.Tests.Scenes;

namespace Straylight.Editor.Core.Tests.Settings;

/// <summary>The settings page over a scene of the test game; skips the test on a machine with no GPU.</summary>
internal sealed class SettingsViewModelTestsBuilder : IDisposable
{
    private readonly EditorSceneTestsBuilder _scene = new EditorSceneTestsBuilder();

    public EditorScene Scene { get; private set; } = null!;

    public EditorScene Open()
    {
        Scene = _scene.Open("Scenes/Yard.slscene", "{ \"id\": \"0000000000000001\", \"name\": \"Lamp\", \"transform\": {}, \"pointLight\": { \"intensity\": 60 } }");
        return Scene;
    }

    public SettingsViewModel Build(SettingsScope scope)
    {
        if (Scene is null)
        {
            Open();
        }

        return new SettingsViewModel(Scene!, scope);
    }

    public void Dispose()
    {
        _scene.Dispose();
    }

    /// <summary>The row of the shown sections that sets the binding with the id.</summary>
    public static KeyBindingRowViewModel FindRow(SettingsViewModel settings, string id)
    {
        for (int section = 0; section < settings.Sections.Count; section++)
        {
            IReadOnlyList<ISettingsRow> rows = settings.Sections[section].Rows;
            for (int index = 0; index < rows.Count; index++)
            {
                KeyBindingRowViewModel? row = rows[index] as KeyBindingRowViewModel;
                if (row is not null && row.Binding.Id == id)
                {
                    return row;
                }
            }
        }

        throw new InvalidOperationException("No row sets " + id + ".");
    }

    /// <summary>What an extension adds: a category of its own on the Editor tab and a section in the project's Graphics.</summary>
    public sealed class ExtensionSettings : ISettingsProvider
    {
        public void AddTo(SettingsPages pages, EditorScene scene)
        {
            SettingsCategory own = pages.GetCategory(SettingsScope.Editor, "Architect", "Cube");
            own.GetSection("Walls");
            SettingsCategory graphics = pages.GetCategory(SettingsScope.Project, GraphicsSettings.Category, "Look");
            graphics.GetSection("Architect");
        }
    }
}
