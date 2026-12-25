using System.Text.Json.Nodes;

using Straylight.Engine.Services.Configuration;

namespace Straylight.Engine.Services.Tests.Configuration;

public class SettingsTests
{
    private enum Quality
    {
        Low,
        High,
    }

    private readonly ConfigurationManagerTestsBuilder _builder = new ConfigurationManagerTestsBuilder();

    [Fact]
    public void AppliesTheValuesItNames()
    {
        ConfigVariable rayTracing = ConfigVariable.CreateBoolean("r.RayTracing", "Traces rays.", true);
        ConfigVariable quality = ConfigVariable.CreateChoice("r.Quality", "How good.", Quality.Low);
        ConfigVariable scale = ConfigVariable.CreateNumber("time.Scale", "Game speed.", 1f);
        ConfigVariable cascades = ConfigVariable.CreateInteger("r.Cascades", "Shadow cascades.", 4);
        ConfigurationManager configuration = _builder.WithVariable(rayTracing).WithVariable(quality).WithVariable(scale).WithVariable(cascades).Build();

        string[] problems = configuration.Apply("""
            {
              "$schema": ".schemas/settings.schema.json",
              // a comment
              "r.RayTracing": false,
              "R.QUALITY": "high",
              "time.Scale": 0.5,
              "r.Cascades": 2,
            }
            """);

        problems.Should().BeEmpty();
        rayTracing.Boolean.Should().BeFalse();
        quality.Integer.Should().Be((int)Quality.High);
        scale.Number.Should().Be(0.5f);
        cascades.Integer.Should().Be(2);
    }

    [Fact]
    public void ResetsTheSavedValuesItLeavesOut()
    {
        ConfigVariable rayTracing = ConfigVariable.CreateBoolean("r.RayTracing", "Traces rays.", true);
        ConfigurationManager configuration = _builder.WithVariable(rayTracing).Build();
        rayTracing.Set(false);

        string[] problems = configuration.Apply("{}");

        problems.Should().BeEmpty();
        rayTracing.Boolean.Should().BeTrue();
    }

    [Fact]
    public void ReportsAndSkipsBadValues()
    {
        ConfigVariable rayTracing = ConfigVariable.CreateBoolean("r.RayTracing", "Traces rays.", true);
        ConfigVariable quality = ConfigVariable.CreateChoice("r.Quality", "How good.", Quality.Low);
        ConfigurationManager configuration = _builder.WithVariable(rayTracing).WithVariable(quality).Build();

        string[] problems = configuration.Apply("""{ "r.RayTracing": false, "r.Quality": "Ultra", "r.Size": [1, 2] }""");

        problems.Should().Equal(
            "'Ultra' is not one of Low, High for r.Quality.",
            "r.Size must be a boolean, a number or a string.");
        rayTracing.Boolean.Should().BeFalse();
        quality.Integer.Should().Be((int)Quality.Low);
        _builder.Output.Count.Should().Be(2, "each problem is logged as well");
    }

    [Fact]
    public void KeepsValuesForVariablesDeclaredLater()
    {
        ConfigurationManager configuration = _builder.Build();

        string[] problems = configuration.Apply("""{ "audio.Volume": 0.25 }""");
        string[] waiting = configuration.GetUnclaimed();
        ConfigVariable volume = ConfigVariable.CreateNumber("audio.Volume", "How loud.", 1f);
        configuration.Add(volume);

        problems.Should().BeEmpty();
        waiting.Should().Equal("audio.Volume");
        volume.Number.Should().Be(0.25f);
        configuration.GetUnclaimed().Should().BeEmpty();
    }

    [Fact]
    public void WhatTheRunIsGivenGoesOverTheFilesNowOrOnceDeclared()
    {
        ConfigVariable rayTracing = ConfigVariable.CreateBoolean("r.RayTracing", "Traces rays.", true);
        ConfigurationManager configuration = _builder.WithVariable(rayTracing).Build();
        configuration.Apply("""{ "r.RayTracing": true, "audio.Volume": 0.25 }""");

        configuration.SetForRun("r.raytracing", "false");
        configuration.SetForRun("audio.Volume", "0.5");
        configuration.SetForRun("debug.Page", "true");
        string[] waiting = configuration.GetUnclaimed();
        ConfigVariable volume = ConfigVariable.CreateNumber("audio.Volume", "How loud.", 1f);
        ConfigVariable page = ConfigVariable.CreateBoolean("debug.Page", "Shows the page.", false, false);
        configuration.Add(volume);
        configuration.Add(page);

        waiting.Should().Equal("audio.Volume", "debug.Page");
        rayTracing.Boolean.Should().BeFalse();
        volume.Number.Should().Be(0.5f);
        page.Boolean.Should().BeTrue("a run sets what no file may");
        configuration.GetUnclaimed().Should().BeEmpty();
    }

    [Fact]
    public void ReportsAMalformedFileAndLeavesTheDefaults()
    {
        ConfigVariable rayTracing = ConfigVariable.CreateBoolean("r.RayTracing", "Traces rays.", true);
        ConfigurationManager configuration = _builder.WithVariable(rayTracing).Build();
        rayTracing.Set(false);

        string[] problems = configuration.Apply("{ not json");

        problems.Should().ContainSingle().Which.Should().StartWith("The settings are not valid JSON:");
        rayTracing.Boolean.Should().BeTrue();
    }

    [Fact]
    public void WritesOnlyTheSavedValuesThatDifferFromTheirDefaults()
    {
        ConfigVariable rayTracing = ConfigVariable.CreateBoolean("r.RayTracing", "Traces rays.", true);
        ConfigVariable quality = ConfigVariable.CreateChoice("r.Quality", "How good.", Quality.Low);
        ConfigVariable scale = ConfigVariable.CreateNumber("time.Scale", "Game speed.", 1f);
        ConfigVariable debugView = ConfigVariable.CreateInteger("r.DebugView", "What to show.", 0, false);
        ConfigVariable cascades = ConfigVariable.CreateInteger("r.Cascades", "Shadow cascades.", 4);
        ConfigurationManager configuration = _builder.WithVariable(rayTracing).WithVariable(quality).WithVariable(scale).WithVariable(debugView).WithVariable(cascades).Build();
        rayTracing.Set(false);
        quality.Set((int)Quality.High);
        debugView.Set(3);
        cascades.Set(2);

        string json = configuration.Write();

        json.ReplaceLineEndings("\n").Should().Be("""
            {
              "r.Cascades": 2,
              "r.Quality": "High",
              "r.RayTracing": false
            }

            """);
    }

    [Fact]
    public void WritesWhatItsFileGivesForNamesNobodyHasDeclaredHere()
    {
        ConfigVariable scale = ConfigVariable.CreateNumber("time.Scale", "Game speed.", 1f);
        ConfigurationManager configuration = _builder.WithVariable(scale).Build();
        configuration.Apply("""{ "snd.Volume": 0.50, "ui.Title": true, "snd.Device": "Headphones", "snd.Track": "007" }""");
        scale.Set(0.25f);

        string json = configuration.Write();

        json.ReplaceLineEndings("\n").Should().Be("""
            {
              "snd.Device": "Headphones",
              "snd.Track": "007",
              "snd.Volume": 0.5,
              "time.Scale": 0.25,
              "ui.Title": true
            }

            """);
    }

    [Fact]
    public void WritesADefaultItsFileGivesUntilItIsSetToAnotherValue()
    {
        ConfigVariable scale = ConfigVariable.CreateNumber("time.Scale", "Game speed.", 1f);
        ConfigVariable cascades = ConfigVariable.CreateInteger("r.Cascades", "Shadow cascades.", 4);
        ConfigurationManager configuration = _builder.WithVariable(scale).WithVariable(cascades).Build();
        configuration.Apply("""{ "time.Scale": 1.0, "r.Cascades": 2 }""");

        string given = configuration.Write();
        cascades.Reset();
        string reset = configuration.Write();

        given.ReplaceLineEndings("\n").Should().Be("{\n  \"r.Cascades\": 2,\n  \"time.Scale\": 1\n}\n");
        reset.ReplaceLineEndings("\n").Should().Be("{\n  \"time.Scale\": 1\n}\n");
    }

    [Fact]
    public void WhatItWritesReadsBack()
    {
        ConfigVariable scale = ConfigVariable.CreateNumber("time.Scale", "Game speed.", 1f);
        ConfigurationManager configuration = _builder.WithVariable(scale).Build();
        scale.Set(0.25f);
        string json = configuration.Write();
        scale.Reset();

        string[] problems = configuration.Apply(json);

        problems.Should().BeEmpty();
        scale.Number.Should().Be(0.25f);
    }

    [Fact]
    public void ItsSchemaListsTheSavedVariablesWithTheirHelpAndValues()
    {
        ConfigVariable rayTracing = ConfigVariable.CreateBoolean("r.RayTracing", "Traces rays.", true);
        ConfigVariable quality = ConfigVariable.CreateChoice("r.Quality", "How good.", Quality.Low);
        ConfigVariable cascades = ConfigVariable.CreateInteger("r.Cascades", "Shadow cascades.", 4);
        ConfigVariable debugView = ConfigVariable.CreateInteger("r.DebugView", "What to show.", 0, false);
        ConfigurationManager configuration = _builder.WithVariable(rayTracing).WithVariable(quality).WithVariable(cascades).WithVariable(debugView).Build();

        JsonObject schema = configuration.CreateSchema();

        JsonObject properties = schema["properties"]!.AsObject();
        properties.Count.Should().Be(4);
        properties["r.RayTracing"]!.ToJsonString().Should().Be("""{"description":"Traces rays.","type":"boolean","default":true}""");
        properties["r.Quality"]!.ToJsonString().Should().Be("""{"description":"How good.","type":"string","enum":["Low","High"],"default":"Low"}""");
        properties["r.Cascades"]!.ToJsonString().Should().Be("""{"description":"Shadow cascades.","type":"integer","default":4}""");
        schema["additionalProperties"]!.GetValue<bool>().Should().BeFalse();
    }

    [Fact]
    public void ReadsThePlayersSettingsOverTheGames()
    {
        ConfigVariable volume = ConfigVariable.CreateNumber("audio.Volume", "How loud.", 1f);
        ConfigVariable vsync = ConfigVariable.CreateBoolean("window.VSync", "Waits for the screen.", false);
        ConfigurationManager configuration = _builder.WithVariable(volume).WithVariable(vsync).Build();
        configuration.Apply("""{ "audio.Volume": 0.5 }""");

        string[] problems = configuration.ApplyPlayer("""{ "window.VSync": true }""");

        problems.Should().BeEmpty();
        volume.Number.Should().Be(0.5f, "what the player never set stays as the game says");
        vsync.Boolean.Should().BeTrue();
    }

    [Fact]
    public void WritesOnlyWhatThePlayerSetApartFromTheGame()
    {
        ConfigVariable volume = ConfigVariable.CreateNumber("audio.Volume", "How loud.", 1f);
        ConfigVariable vsync = ConfigVariable.CreateBoolean("window.VSync", "Waits for the screen.", false);
        ConfigurationManager configuration = _builder.WithVariable(volume).WithVariable(vsync).Build();
        configuration.Apply("""{ "audio.Volume": 0.5 }""");
        configuration.ApplyPlayer("{}");
        vsync.Set(true);

        string? json = configuration.WritePlayer();

        JsonObject written = JsonNode.Parse(json!)!.AsObject();
        written.Count.Should().Be(1);
        written["window.VSync"]!.GetValue<bool>().Should().BeTrue();
    }

    [Fact]
    public void WritesNoPlayersSettingsWhenTheyMatchTheGames()
    {
        ConfigVariable volume = ConfigVariable.CreateNumber("audio.Volume", "How loud.", 1f);
        ConfigurationManager configuration = _builder.WithVariable(volume).Build();
        configuration.Apply("""{ "audio.Volume": 0.5 }""");
        configuration.ApplyPlayer("""{ "audio.Volume": 0.8 }""");
        volume.Set(0.5f);

        string? json = configuration.WritePlayer();

        json.Should().BeNull("the player's file can go");
    }

    [Fact]
    public void ThePlayersValueForALaterVariableWinsOverTheGames()
    {
        ConfigurationManager configuration = _builder.Build();
        configuration.Apply("""{ "audio.Volume": 0.5 }""");
        configuration.ApplyPlayer("""{ "audio.Volume": 0.8 }""");
        ConfigVariable volume = ConfigVariable.CreateNumber("audio.Volume", "How loud.", 1f);

        configuration.Add(volume);
        volume.Set(0.5f);
        string? json = configuration.WritePlayer();

        json.Should().BeNull("the game's value, which the player's file set over, is known for a variable declared late");
    }

    [Fact]
    public void ReportsAndSkipsNumbersOutsideTheirRangeOrNotFinite()
    {
        ConfigVariable volume = ConfigVariable.CreateNumber("audio.Volume", "How loud.", 1f, 0, 1);
        ConfigVariable scale = ConfigVariable.CreateNumber("r.Scale", "How big.", 0.5f);
        ConfigurationManager configuration = _builder.WithVariable(volume).WithVariable(scale).Build();

        string[] problems = configuration.Apply("""{ "audio.Volume": 5, "r.Scale": "NaN" }""");
        string written = configuration.Write();

        problems.Should().Equal(
            "'5' is not from 0 to 1 for audio.Volume.",
            "'NaN' is not a number for r.Scale.");
        volume.Number.Should().Be(1);
        scale.Number.Should().Be(0.5f);
        written.Should().NotContain("NaN");
    }

    [Fact]
    public void ItsSchemaGivesARangedVariablesLeastAndMost()
    {
        ConfigVariable volume = ConfigVariable.CreateNumber("audio.Volume", "How loud.", 1f, 0, 1);
        ConfigVariable input = ConfigVariable.CreateNumber("audio.Input", "How raised.", -0.1f, -24, 24);
        ConfigVariable weights = ConfigVariable.CreateInteger("r.SkinWeights", "How many joints.", 8, 1, 8);
        ConfigurationManager configuration = _builder.WithVariable(volume).WithVariable(input).WithVariable(weights).Build();

        JsonObject schema = configuration.CreateSchema();

        JsonObject properties = schema["properties"]!.AsObject();
        properties["audio.Volume"]!.ToJsonString().Should().Be("""{"description":"How loud.","type":"number","default":1,"minimum":0,"maximum":1}""");
        properties["audio.Input"]!.ToJsonString().Should().Be("""{"description":"How raised.","type":"number","default":-0.1,"minimum":-24,"maximum":24}""");
        properties["r.SkinWeights"]!.ToJsonString().Should().Be("""{"description":"How many joints.","type":"integer","default":8,"minimum":1,"maximum":8}""");
    }

    [Fact]
    public void NoFileSetsAVariableThatIsNotSavedWhetherDeclaredBeforeOrAfter()
    {
        ConfigVariable before = ConfigVariable.CreateInteger("r.DebugView", "What to show.", 0, false);
        ConfigurationManager configuration = _builder.WithVariable(before).Build();

        string[] problems = configuration.Apply("""{ "r.DebugView": 3, "r.DebugPass": 3 }""");
        configuration.ApplyPlayer("""{ "r.DebugPass": 4 }""");
        ConfigVariable after = ConfigVariable.CreateInteger("r.DebugPass", "Which pass.", 0, false);
        configuration.Add(after);

        problems.Should().BeEmpty();
        before.Integer.Should().Be(0);
        after.Integer.Should().Be(0);
        configuration.GetUnclaimed().Should().BeEmpty();
    }

    [Fact]
    public void TellsEachOwnerOnceWhenSettingsAreAppliedAgain()
    {
        ConfigVariable width = ConfigVariable.CreateInteger("window.Width", "The window's width.", 800);
        ConfigVariable height = ConfigVariable.CreateInteger("window.Height", "The window's height.", 600);
        ConfigVariable volume = ConfigVariable.CreateNumber("audio.Volume", "The volume.", 1f, 0, 1);
        ConfigurationManager configuration = _builder.WithVariable(width).WithVariable(height).WithVariable(volume).Build();
        configuration.Apply("""{ "window.Width": 1280, "window.Height": 720, "audio.Volume": 0.5 }""");
        List<string> heard = new List<string>();
        configuration.Changed += variable => heard.Add(variable.Name + " " + variable.Text);

        string[] problems = configuration.Apply("""{ "window.Width": 1920, "window.Height": 720, "audio.Volume": "loud" }""");

        heard.Should().BeEquivalentTo(new string[] { "window.Width 1920", "audio.Volume 1" }, "a variable hears of its new value once, one left as it was hears nothing, and one the file gets wrong goes back to its default");
        problems.Should().ContainSingle();
        width.Integer.Should().Be(1920);
        volume.Number.Should().Be(1);
    }

    [Fact]
    public void PutsBackAVariableTheSettingsNoLongerName()
    {
        ConfigVariable width = ConfigVariable.CreateInteger("window.Width", "The window's width.", 800);
        ConfigurationManager configuration = _builder.WithVariable(width).Build();
        configuration.Apply("""{ "window.Width": 1280 }""");
        int heard = 0;
        width.Changed += variable => heard++;

        configuration.Apply("{}");

        width.Integer.Should().Be(800);
        heard.Should().Be(1);
    }
}
