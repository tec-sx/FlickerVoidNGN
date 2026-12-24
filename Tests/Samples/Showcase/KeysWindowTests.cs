using Straylight.Extensions.Debug;
using Straylight.Framework;
using Straylight.Framework.Texts;

namespace Straylight.Samples.Showcase.Tests;

/// <summary>The keys a visitor reads on the debug page are those of the input map.</summary>
public sealed class KeysWindowTests : IDisposable
{
    private readonly LevelTestsBuilder _builder = new LevelTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void EveryActionOfTheMapIsToldWithItsKeysAndF1WithThem()
    {
        Game game = _builder.Build("Valley", false);
        KeysWindow window = game.Modules.Get<DebugExtension>().Page!.Windows.OfType<KeysWindow>().Single();
        DebugText text = new DebugText();
        text.CutTo();

        window.Tell(text);

        string told = System.Text.Encoding.UTF8.GetString(text.Bytes);
        TestContext.Current.TestOutputHelper!.WriteLine(told);
        string[] lines = told.TrimEnd('\0', '\n').Split('\n');

        // The mouse's movement is told with the button held for it, and F1 is the page's own.
        lines.Should().HaveCount(game.Input!.Map.Actions.Count);
        lines.Should().OnlyContain(line => line.Length > 27 && line[26] == ' ' && line[27] != ' ' && line[0] != ' ');
        lines[0].Should().Be("PgDn                       next level");
        lines.Should().Contain("W / A / S / D              move");
        lines[^1].Should().Be("F1                         hide or show this page");
    }

    [Fact]
    public void ThePageIsShownFromTheStartOnlyWhereItIsAskedFor()
    {
        Game game = _builder.Build("Valley", false);
        bool hidden = !game.Modules.Get<DebugExtension>().Page!.Visible;
        using LevelTestsBuilder other = new LevelTestsBuilder();
        other.Setup.ShowsKeys = true;

        Game shown = other.Build("Valley", false);

        hidden.Should().BeTrue();
        DebugInterface page = shown.Modules.Get<DebugExtension>().Page!;
        page.Visible.Should().BeTrue();
        page.Windows.Where(window => window.IsOpen).Should().ContainSingle().Which.Should().BeOfType<KeysWindow>("nothing else lies over the level");
    }
}
