using System.Text;

using Straylight.Editor.Core.Music;

namespace Straylight.Editor.Core.Tests.Music;

public sealed class MusicScriptsTests
{
    [Fact]
    public void FindsTheTagsTheAskMusicEffectsOfAFlowAskFor()
    {
        string flow = """
            { "nodes": [
              { "id": "start", "type": "start" },
              { "id": "inn", "type": "applyEffects", "effects": [ { "type": "askMusic", "tag": "Music.Street.Inn" } ] },
              { "id": "off", "type": "applyEffects", "effects": [ { "type": "releaseMusic", "tag": "Music.Drums" } ] },
              { "id": "key", "type": "applyEffects", "effects": [ { "type": "askMusic", "tag": "Music.KeyFound" }, { "type": "askMusic", "tag": "Music.Street.Inn" } ] }
            ] }
            """;

        MusicScriptAsks? asks = MusicScripts.Read("Quests/Cellar.slflow", Encoding.UTF8.GetBytes(flow));

        asks.Should().NotBeNull();
        asks!.Name.Should().Be("Cellar");
        asks.Asks.Should().Equal("Music.Street.Inn", "Music.KeyFound");
    }

    [Fact]
    public void ReadsAFileWithComments()
    {
        string flow = """{ "nodes": [ { "type": "applyEffects", "effects": [ { "type": "askMusic", "tag": "Music.Inn" }, ] }, /* the inn */ ] }""";

        MusicScriptAsks? asks = MusicScripts.Read("Cellar.slflow", Encoding.UTF8.GetBytes(flow));

        asks!.Asks.Should().Equal("Music.Inn");
    }

    [Fact]
    public void ReadsNothingFromAFileThatAsksForNoTagOrIsNotJson()
    {
        MusicScripts.Read("Items/Ale.sldata", Encoding.UTF8.GetBytes("""{ "effects": [ { "type": "setFact", "fact": "Drunk", "value": true } ] }""")).Should().BeNull();
        MusicScripts.Read("Items/Broken.sldata", Encoding.UTF8.GetBytes("{ not json")).Should().BeNull();
    }
}
