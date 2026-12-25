using System;
using System.Collections.Generic;
using System.IO;

using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Persistence.Json;
using Straylight.Engine.Services.Configuration;
using Straylight.Framework;

namespace Straylight.Editor.Core.Settings;

/// <summary>
/// The project's Graphics category: the game's saved rendering console variables (<c>r.</c>) in sections, each set in the edited
/// game at once and written to the project's settings file (<see cref="ProjectFile.SettingsExtension"/>), which the game reads when it starts
/// and which can be edited by hand when a setting breaks the editor.
/// </summary>
public sealed class GraphicsSettings : ISettingsProvider
{
    public const string Category = "Graphics";
    public const string Prefix = "r.";

    public const string Lighting = "Lighting";
    public const string AntiAliasing = "Anti-aliasing";
    public const string Picture = "Picture";

    public void AddTo(SettingsPages pages, EditorScene scene)
    {
        SettingsCategory category = pages.GetCategory(SettingsScope.Project, Category, "Look");
        Writer writer = new Writer(scene);
        category.Note = "Kept in " + writer.File + "; remove a line there to put a setting back to its default.";
        Action save = writer.Save;
        category.AddReset(writer.Reset);
        category.GetSection(Lighting);
        category.GetSection(AntiAliasing);
        category.GetSection(Picture);
        ReadOnlySpan<ConfigVariable> variables = scene.Game.Engine.Configuration.Variables;
        foreach (ConfigVariable variable in variables)
        {
            if (!variable.Saved || !variable.Name.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string sectionName = GetSection(variable.Name);
            SettingsSection section = category.GetSection(sectionName);
            SettingViewModel row = CreateRow(variable, save);
            section.Add(row);
        }
    }

    /// <summary>The section a rendering variable is shown in: lights and probes, upscaling, or the rest of the picture.</summary>
    public static string GetSection(string name)
    {
        if (name.Contains("AntiAliasing", StringComparison.Ordinal) || name.Contains("Reconstruction", StringComparison.Ordinal))
        {
            return AntiAliasing;
        }

        if (name.Contains("Light", StringComparison.Ordinal) || name.Contains("Probes", StringComparison.Ordinal) || name.Contains("RayTracing", StringComparison.Ordinal))
        {
            return Lighting;
        }

        return Picture;
    }

    private static SettingViewModel CreateRow(ConfigVariable variable, Action save)
    {
        if (variable.Kind == ConfigValueKind.Boolean)
        {
            return new SwitchSettingViewModel(variable, save);
        }

        if (variable.Choices.Length > 0)
        {
            return new ChoiceSettingViewModel(variable, save);
        }

        return new TextSettingViewModel(variable, save);
    }

    /// <summary>Writes the game's saved variables to the project's settings file, and puts them back to their defaults.</summary>
    private sealed class Writer
    {
        public readonly string File;

        private readonly EditorScene _scene;

        public Writer(EditorScene scene)
        {
            _scene = scene;
            File = scene.Project.GetBeside(ProjectFile.SettingsExtension);
        }

        public void Save()
        {
            string json = _scene.Game.Engine.Configuration.Write();
            JsonText.Save(File, json);
        }

        public void Reset()
        {
            ReadOnlySpan<ConfigVariable> variables = _scene.Game.Engine.Configuration.Variables;
            foreach (ConfigVariable variable in variables)
            {
                if (variable.Saved)
                {
                    variable.Reset();
                }
            }

            Save();
        }
    }
}
