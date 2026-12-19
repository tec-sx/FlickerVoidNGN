using System;
using System.Collections.Generic;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Settings;
using Straylight.Editor.Tests;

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
        names.Should().Equal("Viewport", "Mesh", "Greybox", "Architect");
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
        names.Should().Equal(GraphicsSettings.Lighting, GraphicsSettings.Upscaling, GraphicsSettings.Picture);
        settings.Sections[0].Rows.Should().NotBeEmpty();
        GraphicsSettings.GetSection("r.RayTracing").Should().Be(GraphicsSettings.Lighting);
        GraphicsSettings.GetSection("r.ViewportUpscaling").Should().Be(GraphicsSettings.Upscaling);
        GraphicsSettings.GetSection("r.VSync").Should().Be(GraphicsSettings.Picture);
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
    public void AListeningBindingTakesTheNextKeyAndEscapeKeepsTheOld()
    {
        SettingsViewModel settings = _builder.Build(SettingsScope.Editor);
        KeyBindingRowViewModel select = (KeyBindingRowViewModel)settings.Sections[0].Rows[0];
        KeyBindingRowViewModel move = (KeyBindingRowViewModel)settings.Sections[0].Rows[1];

        select.Listen();
        move.Listen();
        bool selectStopped = !select.IsListening;
        settings.TakeKey(ViewportKey.Escape, false).Should().BeTrue();
        string kept = move.KeyText;
        move.Listen();
        settings.TakeKey(ViewportKey.Q, false);

        selectStopped.Should().BeTrue("one binding listens at a time");
        kept.Should().Be("W");
        move.KeyText.Should().Be("Q");
        move.Clash.Should().Be("Also Select");
        select.HasClash.Should().BeTrue();
        settings.TakeKey(ViewportKey.Q, false).Should().BeFalse("nothing listens any more");
        KeyBindings bindings = _builder.Scene.Tools.Bindings;
        bindings.Get(ViewportBindings.Move)!.Chord.Key.Should().Be(ViewportKey.Q);
    }

    [Fact]
    public void ResetPutsTheCategoryBack()
    {
        SettingsViewModel settings = _builder.Build(SettingsScope.Editor);
        KeyBindingRowViewModel select = (KeyBindingRowViewModel)settings.Sections[0].Rows[0];
        select.Clear();
        string cleared = select.KeyText;

        settings.ResetToDefaults();

        cleared.Should().Be("None");
        select.KeyText.Should().Be("Q");
        select.IsChanged.Should().BeFalse();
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
