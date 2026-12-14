using System.Text;

using FlickerVoid.EditorLegacy.Core.Music;

namespace FlickerVoid.EditorLegacy.Core.Tests.Music;

public sealed class MusicScriptsTests
{
    [Fact]
    public void FindsTheTagsAFlowOrDataFilesAskMusicNodesAndEffectsAskFor()
    {
        string flow = """
            { "nodes": [
              { "$type": "start", "id": "start" },
              { "$type": "askMusic", "id": "inn", "tag": "Music.Street.Inn" },
              { "$type": "askMusic", "id": "off", "tag": "Music.Drums", "release": true },
              { "$type": "applyEffects", "effects": { "effects": [ { "$type": "askMusic", "tag": "Music.KeyFound" }, { "$type": "askMusic", "tag": "Music.Street.Inn" } ] } }
            ] }
            """;

        MusicScriptAsks? asks = MusicScripts.Read("Quests/Cellar.fvflow", Encoding.UTF8.GetBytes(flow));

        asks.Should().NotBeNull();
        asks!.Name.Should().Be("Cellar");
        asks.Asks.Should().Equal("Music.Street.Inn", "Music.KeyFound");
    }

    [Fact]
    public void ReadsNothingFromAFileThatAsksForNoTagOrIsNotJson()
    {
        MusicScripts.Read("Items/Ale.fvdata", Encoding.UTF8.GetBytes("""{ "effects": [ { "$type": "fact", "fact": "Drunk" } ] }""")).Should().BeNull();
        MusicScripts.Read("Items/Broken.fvdata", Encoding.UTF8.GetBytes("{ not json")).Should().BeNull();
    }
}
