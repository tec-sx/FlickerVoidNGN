using FlickerVoid.EditorLegacy.Assets;

namespace FlickerVoid.EditorLegacy.Assets.Tests;

public sealed class ContentFileFinderTests
{
    [Fact]
    public void ListsOnlyTheDataAssetsOfTheTypeAFieldTakes()
    {
        using ContentFileFinderTestsBuilder builder = new();
        builder
            .WithFile("Items/Ale.fvdata", """{ "type": "item" }""")
            .WithFile("Items/Key.fvdata", """
                // The cellar key, with a comment as content files may have.
                { "$schema": "../.schemas/data.schema.json", "type": "item", }
                """)
            .WithFile("Abilities/Lockpick.fvdata", """{ "type": "ability" }""")
            .WithFile("Sounds/Dog.fvsound", """{ "files": [] }""")
            .WithFile("Broken.fvdata", "{ not json");
        ContentFileFinder finder = builder.Build();

        IReadOnlyList<string> items = finder.Find([".fvdata"], "item");
        IReadOnlyList<string> sounds = finder.Find([".fvsound", ".fvdata"], "sound");
        IReadOnlyList<string> any = finder.Find([".fvdata"]);

        items.Should().Equal("Items/Ale.fvdata", "Items/Key.fvdata");
        sounds.Should().Equal("Sounds/Dog.fvsound");
        any.Should().HaveCount(4);
    }

    [Fact]
    public void ListsOnlyTheMusicOrOnlyTheAmbiencesAFieldTakes()
    {
        using ContentFileFinderTestsBuilder builder = new();
        builder
            .WithFile("Music/Street.fvmusic", """{ "tempo": 96 }""")
            .WithFile("Music/StreetAmbience.fvmusic", """{ "tempo": 0 }""");
        ContentFileFinder finder = builder.Build();

        IReadOnlyList<string> music = finder.Find([".fvmusic", ".fvdata"], "music", "Music");
        IReadOnlyList<string> ambiences = finder.Find([".fvmusic", ".fvdata"], "music", "Ambience");

        music.Should().Equal("Music/Street.fvmusic");
        ambiences.Should().Equal("Music/StreetAmbience.fvmusic");
    }
}
