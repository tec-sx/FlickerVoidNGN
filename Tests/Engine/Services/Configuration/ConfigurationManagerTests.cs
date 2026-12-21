using Straylight.Engine.Services.Configuration;

namespace Straylight.Engine.Services.Tests.Configuration;

public class ConfigurationManagerTests
{
    private readonly ConfigurationManagerTestsBuilder _builder = new ConfigurationManagerTestsBuilder();

    [Fact]
    public void RunsCommandsWithTheirWords()
    {
        string[] received = Array.Empty<string>();
        ConfigCommand teleport = new ConfigCommand("player.Teleport", "Moves the player.", words =>
        {
            received = words;
            return "Moved.";
        });
        ConfigurationManager configuration = _builder.WithCommand(teleport).Build();

        string output = configuration.Execute("  player.teleport   1  2 3 ");

        output.Should().Be("Moved.");
        received.Should().Equal("1", "2", "3");
    }

    [Fact]
    public void ShowsAndSetsVariables()
    {
        ConfigVariable scale = ConfigVariable.CreateNumber("time.Scale", "Game speed.", 1f);
        ConfigurationManager configuration = _builder.WithVariable(scale).Build();

        string shown = configuration.Execute("TIME.scale");
        string set = configuration.Execute("time.scale 0.5");

        shown.Should().Be("time.Scale = 1");
        set.Should().Be("time.Scale = 0.5");
        scale.Number.Should().Be(0.5f);
    }

    [Fact]
    public void TellsWhenAnyVariableChanges()
    {
        ConfigVariable paused = ConfigVariable.CreateBoolean("physics.Paused", "Stops physics.", false);
        ConfigurationManager configuration = _builder.WithVariable(paused).Build();
        ConfigVariable? changed = null;
        configuration.Changed += variable => changed = variable;

        configuration.Execute("physics.paused true");

        changed.Should().BeSameAs(paused);
    }

    [Fact]
    public void TextVariablesTakeTheRestOfTheLine()
    {
        ConfigVariable greeting = ConfigVariable.CreateText("debug.Greeting", "Text to show.", "hello");
        ConfigurationManager configuration = _builder.WithVariable(greeting).Build();

        configuration.Execute("debug.greeting good evening");

        greeting.Text.Should().Be("good evening");
    }

    [Fact]
    public void ReportsUnknownNames()
    {
        ConfigurationManager configuration = _builder.Build();

        string output = configuration.Execute("fly");

        output.Should().Be("Unknown command 'fly'. Type help for a list.");
    }

    [Fact]
    public void IgnoresEmptyLines()
    {
        ConfigurationManager configuration = _builder.Build();

        string output = configuration.Execute("   ");

        output.Should().BeEmpty();
    }

    [Fact]
    public void HelpListsEntriesStartingWithTheGivenText()
    {
        ConfigVariable paused = ConfigVariable.CreateBoolean("physics.Paused", "Stops physics.", false);
        ConfigVariable scale = ConfigVariable.CreateNumber("time.Scale", "Game speed.", 1f);
        ConfigurationManager configuration = _builder.WithVariable(scale).WithVariable(paused).Build();

        string all = configuration.Execute("help");
        string physics = configuration.Execute("help physics");

        string[] lines = all.Split('\n');
        lines.Should().Equal(
            "help  Lists the commands and variables, or those starting with the given text.",
            "physics.Paused  Stops physics.",
            "time.Scale  Game speed.");
        physics.Should().Be("physics.Paused  Stops physics.");
    }

    [Fact]
    public void ANameTakenByAVariableOrACommandThrows()
    {
        ConfigVariable first = ConfigVariable.CreateBoolean("debug.Thing", "First.", false);
        ConfigCommand second = new ConfigCommand("DEBUG.thing", "Second.", words => "");
        ConfigurationManager configuration = _builder.WithVariable(first).Build();

        Action add = () => configuration.Add(second);

        add.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void FindsEntriesByNameIgnoringCase()
    {
        ConfigVariable scale = ConfigVariable.CreateNumber("time.Scale", "Game speed.", 1f);
        ConfigurationManager configuration = _builder.WithVariable(scale).Build();

        ConfigVariable? found = configuration.FindVariable("TIME.SCALE");
        ConfigCommand? help = configuration.FindCommand("Help");

        found.Should().BeSameAs(scale);
        help.Should().NotBeNull();
        configuration.Variables.Length.Should().Be(1);
    }

#if DEBUG
    [Fact]
    public void IsSetOnTheMainThreadOnlyInDevelopmentBuilds()
    {
        ConfigVariable scale = ConfigVariable.CreateNumber("time.Scale", "Game speed.", 1f);
        ConfigurationManager configuration = _builder.WithVariable(scale).Build();
        Exception? fromConsole = null;
        Exception? fromFile = null;
        Exception? fromCode = null;

        Thread other = new Thread(() =>
        {
            fromConsole = Record.Exception(() => configuration.Execute("time.Scale 2"));
            fromFile = Record.Exception(() => configuration.Apply("{}"));
            fromCode = Record.Exception(() => scale.Set(3f));
        });
        other.Start();
        other.Join();

        fromConsole.Should().BeOfType<InvalidOperationException>();
        fromFile.Should().BeOfType<InvalidOperationException>();
        fromCode.Should().BeOfType<InvalidOperationException>();
    }
#endif
}
