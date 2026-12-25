using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Settings;
using Straylight.Editor.Tests;
using Straylight.Framework;

namespace Straylight.Editor.Core.Tests.Settings;

[Collection(GameCollection.Name)]
public sealed class SettingsViewModelTests : IDisposable
{
    private readonly SettingsViewModelTestsBuilder _builder = new SettingsViewModelTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void TheEditorTabHasTheKeyBindingsInASectionForEachTool()
    {
        SettingsViewModel settings = _builder.Build(SettingsScope.Editor);

        settings.IsEditor.Should().BeTrue();
        settings.Category!.Name.Should().Be(KeyBindingSettings.Category);
        List<string> names = Names(settings.Sections);
        names.Should().Equal("Viewport", "Mesh", "Greybox", "Architect", "Landscape", "Vehicles", "Acts");
        settings.Sections[2].Rows[0].Should().BeOfType<KeyBindingRowViewModel>().Which.KeyText.Should().Be("B");
        settings.CanReset.Should().BeTrue();
    }

    [Fact]
    public void TheProjectTabHasItsOwnCategoriesWithSections()
    {
        SettingsViewModel settings = _builder.Build(SettingsScope.Editor);

        settings.ChooseProject();

        settings.IsProject.Should().BeTrue();
        settings.Categories.Should().ContainSingle();
        settings.Category!.Name.Should().Be(GraphicsSettings.Category);
        List<string> names = Names(settings.Sections);
        names.Should().Equal(GraphicsSettings.Lighting, GraphicsSettings.AntiAliasing, GraphicsSettings.Picture);
        settings.Sections[0].Rows.Should().NotBeEmpty();
        GraphicsSettings.GetSection("r.RayTracing").Should().Be(GraphicsSettings.Lighting);
        GraphicsSettings.GetSection("r.ViewportAntiAliasing").Should().Be(GraphicsSettings.AntiAliasing);
        GraphicsSettings.GetSection("r.VSync").Should().Be(GraphicsSettings.Picture);
    }

    [Fact]
    public void AProjectSettingIsWrittenOverTheCommentsOfTheSettingsFile()
    {
        const string text = "{\n  // Measured on the slow machine.\n  \"r.LocalLights\": true, // the default\n  \"r.Unknown\": 2.50\n}\n";
        EditorScene scene = _builder.Open();
        string file = scene.Project.GetBeside(ProjectFile.SettingsExtension);
        File.WriteAllText(file, text);
        scene.Game.Engine.Configuration.Apply(text);
        SettingsViewModel settings = _builder.Build(SettingsScope.Project);
        SwitchSettingViewModel row = settings.Sections[0].Rows.OfType<SwitchSettingViewModel>().Single(static row => row.Variable.Name == "r.LocalLights");
        SwitchSettingViewModel other = settings.Sections[0].Rows.OfType<SwitchSettingViewModel>().First(static row => row.Variable.Name != "r.LocalLights");

        other.IsOn = !other.IsOn;
        string another = File.ReadAllText(file);
        other.IsOn = !other.IsOn;
        row.IsOn = false;

        another.Should().Contain("\"r.LocalLights\": true, // the default").And.Contain("\"" + other.Variable.Name + "\"");
        File.ReadAllText(file).Should().Be(text.Replace("true", "false"));
    }

    [Fact]
    public void AnExtensionAddsACategoryAndASectionToAnother()
    {
        _builder.Open().Tools.AddSettings(new SettingsViewModelTestsBuilder.ExtensionSettings());
        SettingsViewModel settings = _builder.Build(SettingsScope.Editor);

        settings.Categories.Count.Should().Be(2);
        settings.ChooseCategory("Architect").Should().BeTrue();
        settings.Sections[0].Name.Should().Be("Walls");
        settings.ChooseProject();
        List<string> names = Names(settings.Sections);
        names[names.Count - 1].Should().Be("Architect");
    }

    [Fact]
    public void AListeningBindingTakesTheNextKeyWithItsModifiersAndEscapeKeepsTheOld()
    {
        SettingsViewModel settings = _builder.Build(SettingsScope.Editor);
        KeyBindingRowViewModel selectAll = SettingsViewModelTestsBuilder.FindRow(settings, ViewportBindings.SelectAll);
        KeyBindingRowViewModel hide = SettingsViewModelTestsBuilder.FindRow(settings, ViewportBindings.Hide);

        selectAll.Listen();
        hide.Listen();
        bool selectAllStopped = !selectAll.IsListening;
        settings.TakeKey(ViewportKey.Escape, ChordModifiers.None).Should().BeTrue();
        string kept = hide.KeyText;
        hide.Listen();
        settings.TakeKey(ViewportKey.A, ChordModifiers.None);
        string clash = hide.Clash;
        hide.Listen();
        settings.TakeKey(ViewportKey.A, ChordModifiers.Ctrl | ChordModifiers.Shift);

        selectAllStopped.Should().BeTrue("one binding listens at a time");
        kept.Should().Be("H");
        clash.Should().Be("Also Select all");
        hide.KeyText.Should().Be("Ctrl+Shift+A");
        hide.HasClash.Should().BeFalse();
        settings.TakeKey(ViewportKey.Q, ChordModifiers.None).Should().BeFalse("nothing listens any more");
        KeyBindings bindings = _builder.Scene.Tools.Bindings;
        bindings.Get(ViewportBindings.Hide)!.Chord.Modifiers.Should().Be(ChordModifiers.Ctrl | ChordModifiers.Shift);
    }

    [Fact]
    public void ResetPutsTheCategoryBack()
    {
        SettingsViewModel settings = _builder.Build(SettingsScope.Editor);
        KeyBindingRowViewModel selectAll = SettingsViewModelTestsBuilder.FindRow(settings, ViewportBindings.SelectAll);
        selectAll.Clear();
        string cleared = selectAll.KeyText;

        settings.ResetToDefaults();

        cleared.Should().Be("None");
        selectAll.KeyText.Should().Be("A");
        selectAll.IsChanged.Should().BeFalse();
    }

    private static List<string> Names(IReadOnlyList<SettingsSection> sections)
    {
        List<string> names = new List<string>();
        for (int index = 0; index < sections.Count; index++)
        {
            names.Add(sections[index].Name);
        }

        return names;
    }
}
