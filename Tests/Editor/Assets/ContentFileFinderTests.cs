using FlickerVoid.Editor.Assets;

namespace FlickerVoid.Editor.Assets.Tests;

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
}
