using System.Collections.Generic;
using AwesomeAssertions;
using Straylight.Engine.Services.Configuration;
using Straylight.Framework.Interface.UI.Menus;
using Straylight.Framework.Texts;

namespace Straylight.Framework.Interface.UI.Tests.Menus;

/// <summary>A settings row shows and sets one of the Engine's variables: a switch, a choice or an amount, put back by Reset.</summary>
public sealed class SettingRowTests
{
    [Fact]
    public void ASwitchTurnsItsVariable()
    {
        using SettingRowTestsBuilder builder = new SettingRowTestsBuilder();
        ConfigVariable vsync = builder.Add(ConfigVariable.CreateBoolean("r.Vsync", "Waits for the screen", true));
        SettingRow row = builder.Row(vsync);

        row.Increase();

        row.Kind.Should().Be(SettingKindType.Switch);
        row.IsSwitch.Should().BeTrue();
        vsync.Boolean.Should().BeFalse();
        row.IsOn.Should().BeFalse();
        row.IsDefault.Should().BeFalse();
        row.IsOn = true;
        vsync.Boolean.Should().BeTrue();
    }

    [Fact]
    public void AChoiceStepsRoundItsChoicesShownByTheirNames()
    {
        using SettingRowTestsBuilder builder = new SettingRowTestsBuilder();
        ConfigVariable mode = builder.Add(ConfigVariable.CreateChoice("window.Mode", "How the game's window shows", SettingRowTestsBuilder.WindowModeType.Window));
        SettingRow row = builder.Row(mode);
        row.NameChoices(new LocalizedText[] { new LocalizedText("Mode.Window", "Windowed", null), new LocalizedText("Mode.Borderless", "Borderless", null), new LocalizedText("Mode.Full", "Full screen", null) });

        row.Decrease();

        row.Kind.Should().Be(SettingKindType.Choice);
        mode.Integer.Should().Be((int)SettingRowTestsBuilder.WindowModeType.FullScreen);
        row.Choice.Should().Be(2);
        row.ValueText.Should().Be("Full screen");
        row.Increase();
        row.ValueText.Should().Be("Windowed");
        row.Choices.Count.Should().Be(3);
    }

    [Fact]
    public void ATextVariableIsAChoiceOfTheValuesOffered()
    {
        using SettingRowTestsBuilder builder = new SettingRowTestsBuilder();
        ConfigVariable culture = builder.Game.Game.Engine.Configuration.FindVariable(TextManager.CultureVariable)!;
        SettingRow row = builder.Row(culture);

        row.Offer(new string[] { "en", "fr" }, new LocalizedText[] { new LocalizedText("Language.English", "English", null), new LocalizedText("Language.French", "Français", null) });
        row.Increase();

        culture.Text.Should().Be("fr");
        row.ValueText.Should().Be("Français");
        row.Choice.Should().Be(1);
    }

    [Fact]
    public void AnAmountMovesByItsStepInsideItsRange()
    {
        using SettingRowTestsBuilder builder = new SettingRowTestsBuilder();
        ConfigVariable volume = builder.Add(ConfigVariable.CreateNumber("audio.Music", "The music's loudness", 0.8f));
        SettingRow row = builder.Row(volume);
        row.Minimum = 0;
        row.Maximum = 1;
        row.Step = 0.25f;

        row.Increase();
        float top = volume.Number;
        row.Amount = -3;

        row.Kind.Should().Be(SettingKindType.Amount);
        top.Should().Be(1);
        volume.Number.Should().Be(0);
        row.Amount.Should().Be(0);
        row.ValueText.Should().Be("0");
    }

    [Fact]
    public void ResetPutsTheDefaultBackAndAChangeMadeElsewhereShowsOnRefresh()
    {
        using SettingRowTestsBuilder builder = new SettingRowTestsBuilder();
        ConfigVariable vsync = builder.Add(ConfigVariable.CreateBoolean("r.Vsync", "Waits for the screen", true));
        SettingRow row = builder.Row(vsync);

        vsync.Set(false);
        bool before = row.IsOn;
        row.Refresh();
        bool after = row.IsOn;
        row.ResetCommand.Execute(null);

        before.Should().BeTrue("the row shows what it read last");
        after.Should().BeFalse();
        vsync.Boolean.Should().BeTrue();
        row.IsOn.Should().BeTrue();
        row.IsDefault.Should().BeTrue();
    }

    [Fact]
    public void ItsNameAndAboutAreInTheChosenLanguage()
    {
        using SettingRowTestsBuilder builder = new SettingRowTestsBuilder();
        Dictionary<string, string> french = new Dictionary<string, string>();
        french.Add("Setting.Vsync", "Synchro verticale");
        builder.Game.Game.Texts.Add(new StringTable("fr", french));
        SettingRow row = builder.Row(builder.Add(ConfigVariable.CreateBoolean("r.Vsync", "Waits for the screen", true)));

        string english = row.NameText;
        builder.Game.Game.Engine.Configuration.FindVariable(TextManager.CultureVariable)!.Set("fr");
        row.Refresh();

        english.Should().Be("Vertical sync");
        row.NameText.Should().Be("Synchro verticale");
        row.AboutText.Should().Be("Waits for the screen to draw each frame");
    }

    [Fact]
    public void AnAmountWithItsLimitsTurnedRoundOrGivenNoNumberStaysANumber()
    {
        using SettingRowTestsBuilder builder = new SettingRowTestsBuilder();
        ConfigVariable gain = builder.Add(ConfigVariable.CreateNumber("audio.Test", "A gain", 0.5f));
        SettingRow row = builder.Row(gain);
        row.Minimum = 1;
        row.Maximum = 0;

        row.Increase();
        row.Amount = float.NaN;

        gain.Number.Should().BeApproximately(0.6f, 0.001f);
    }
}
