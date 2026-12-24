namespace Straylight.Tools.Project.Tests;

public sealed class KitComparisonTests : IDisposable
{
    private const string Copied = "Harbour/Source/Quests/QuestsKit.cs";

    private readonly KitTestsBuilder _builder = new KitTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void Tell_ListsTheCopiedKitsWithWhatChangedThereAndHere()
    {
        _builder.Copy("Perks");
        _builder.Replace(KitTestsBuilder.QuestsKit, "Most = 4", "Most = 6");
        _builder.Commit();
        _builder.Write("Harbour/Source/Perks/Mine.cs", "// Mine");
        _builder.Replace("Harbour/Source/Perks/PerksKit.cs", "using", "// Changed\nusing");
        using KitComparison comparison = new KitComparison(_builder.Kits, _builder.Game);

        string[] lines = comparison.Tell().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        lines.Should().HaveCount(3);
        lines[1].Should().MatchRegex("^Perks +[0-9a-f]{8} +nothing +2 files$");
        lines[2].Should().MatchRegex("^Quests +[0-9a-f]{8} +1 file +nothing$");
    }

    [Fact]
    public void Tell_OfOneKit_IsAPatchThatKeepsTheGamesOwnChanges()
    {
        _builder.Copy("Quests");
        _builder.Replace(Copied, "Shown = 3", "Shown = 30");
        _builder.Replace(KitTestsBuilder.QuestsKit, "Most = 4", "Most = 6");
        _builder.Write("Engine/Source/Kits/Narrative/Quests/Added.cs", "namespace Straylight.Kits.Quests;\n");
        using KitComparison comparison = new KitComparison(_builder.Kits, _builder.Game);

        string patch = comparison.Tell("Quests");
        _builder.Apply(patch);

        string kit = _builder.Read(Copied);
        kit.Should().Contain("Most = 6").And.Contain("Shown = 30").And.Contain("namespace Harbour.Quests;");
        _builder.Read("Harbour/Source/Quests/Added.cs").Should().Contain("namespace Harbour.Quests;");
    }

    [Fact]
    public void Tell_OfAModuleThatIsNoCopy_SaysSo()
    {
        _builder.Write("Harbour/Source/Quests/Harbour.Quests.csproj", "<Project />");
        using KitComparison comparison = new KitComparison(_builder.Kits, _builder.Game);

        Action tell = () => comparison.Tell("Quests");

        tell.Should().Throw<InvalidOperationException>().WithMessage("*no copied kit*");
    }
}
