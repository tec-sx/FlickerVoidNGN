using Straylight.Editor.Assets;

namespace Straylight.Editor.Assets.Tests;

public sealed class ContentFileFinderTests
{
    [Fact]
    public void ListsOnlyTheDataAssetsOfTheTypeAFieldTakes()
    {
        using ContentFileFinderTestsBuilder builder = new();
        builder
            .WithFile("Items/Ale.sldata", """{ "type": "item" }""")
            .WithFile("Items/Key.sldata", """
                // The cellar key, with a comment as content files may have.
                { "$schema": "../.schemas/data.schema.json", "type": "item", }
                """)
            .WithFile("Abilities/Lockpick.sldata", """{ "type": "ability" }""")
            .WithFile("Sounds/Dog.slsound", """{ "files": [] }""")
            .WithFile("Broken.sldata", "{ not json");
        ContentFileFinder finder = builder.Build();

        IReadOnlyList<string> items = finder.Find([".sldata"], "item");
        IReadOnlyList<string> sounds = finder.Find([".slsound", ".sldata"], "sound");
        IReadOnlyList<string> any = finder.Find([".sldata"]);

        items.Should().Equal("Items/Ale.sldata", "Items/Key.sldata");
        sounds.Should().Equal("Sounds/Dog.slsound");
        any.Should().HaveCount(4);
    }

    [Fact]
    public void ListsOnlyTheMusicOrOnlyTheAmbiencesAFieldTakes()
    {
        using ContentFileFinderTestsBuilder builder = new();
        builder
            .WithFile("Music/Street.slmusic", """{ "tempo": 96 }""")
            .WithFile("Music/StreetAmbience.slmusic", """{ "tempo": 0 }""");
        ContentFileFinder finder = builder.Build();

        IReadOnlyList<string> music = finder.Find([".slmusic", ".sldata"], "music", "Music");
        IReadOnlyList<string> ambiences = finder.Find([".slmusic", ".sldata"], "music", "Ambience");

        music.Should().Equal("Music/Street.slmusic");
        ambiences.Should().Equal("Music/StreetAmbience.slmusic");
    }
}
