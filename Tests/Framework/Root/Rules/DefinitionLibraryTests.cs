using System.Text.Json;
using System.Text.Json.Serialization;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Tests.Rules;

public class DefinitionLibraryTests
{
    private const string Ale = "{\"type\":\"item\",\"id\":\"Item.Ale\",\"name\":{\"key\":\"Item.Ale.Name\",\"text\":\"Ale\"},\"icon\":\"Icons/Ale.png\",\"weight\":2}";
    private const string Key = "{\"type\":\"item\",\"id\":\"Item.CellarKey\",\"name\":{\"key\":\"Item.CellarKey.Name\",\"text\":\"Cellar key\"},\"weight\":1}";
    private const string Quest = "{\"type\":\"quest\",\"id\":\"Quest.Cellar\"}";

    [Fact]
    public void LoadsTheFilesOfDeclaredKindsUnderAFolder()
    {
        using DefinitionLibraryTestsBuilder builder = new DefinitionLibraryTestsBuilder()
            .WithFile("Items/Ale.sldata", Ale)
            .WithFile("Items/Keys/CellarKey.sldata", Key)
            .WithFile("Items/Cellar.sldata", Quest)
            .WithFile("Items/Notes.txt", "not a definition");
        Tag ale = builder.Tags.Declare("Item.Ale");
        Tag key = builder.Tags.Declare("Item.CellarKey");
        builder.Tags.Declare("Quest.Cellar");
        DefinitionLibrary library = builder.Build();

        int kept = library.LoadFolder("Items");

        kept.Should().Be(2);
        library.Count.Should().Be(2);
        ItemDefinition item = library.Get<ItemDefinition>(ale);
        item.Name.Text.Should().Be("Ale");
        item.Icon.Should().Be("Icons/Ale.png");
        item.Weight.Should().Be(2);
        library.Get<ItemDefinition>(key).Weight.Should().Be(1);
    }

    [Fact]
    public void GivesEveryDefinitionOfAKindInTheOrderTheyWereRead()
    {
        using DefinitionLibraryTestsBuilder builder = new DefinitionLibraryTestsBuilder();
        Tag ale = builder.Tags.Declare("Item.Ale");
        Tag key = builder.Tags.Declare("Item.CellarKey");
        DefinitionLibrary library = builder.Build();

        library.Read(Key);
        library.Read(Ale);
        ReadOnlySpan<ItemDefinition> items = library.All<ItemDefinition>();

        items.Length.Should().Be(2);
        items[0].Id.Should().Be(key);
        items[1].Id.Should().Be(ale);
        library.All<OtherDefinition>().Length.Should().Be(0);
    }

    [Fact]
    public void GivesToolsHowADeclaredKindIsReadAndWritten()
    {
        using DefinitionLibraryTestsBuilder builder = new DefinitionLibraryTestsBuilder();
        DefinitionLibrary library = builder.Build();

        System.Text.Json.Serialization.Metadata.JsonTypeInfo? json = library.GetJson("item");

        json.Should().NotBeNull();
        json!.Type.Should().Be(typeof(ItemDefinition));
        library.GetJson("quest").Should().BeNull();
    }

    [Fact]
    public void AKindAbsentFromTheGameIsLeftOut()
    {
        using DefinitionLibraryTestsBuilder builder = new DefinitionLibraryTestsBuilder();
        builder.Tags.Declare("Quest.Cellar");
        DefinitionLibrary library = builder.Build();

        Definition? read = library.Read(Quest);

        read.Should().BeNull();
        library.Read("{\"id\":\"Quest.Cellar\"}").Should().BeNull();
        library.Count.Should().Be(0);
    }

    [Fact]
    public void ADefinitionOfAnotherKindIsNotGiven()
    {
        using DefinitionLibraryTestsBuilder builder = new DefinitionLibraryTestsBuilder();
        Tag ale = builder.Tags.Declare("Item.Ale");
        DefinitionLibrary library = builder.Build();
        library.Read(Ale);

        bool found = library.TryGet(ale, out OtherDefinition? other);
        Action get = () => library.Get<OtherDefinition>(ale);

        found.Should().BeFalse();
        other.Should().BeNull();
        get.Should().Throw<KeyNotFoundException>();
    }

    [Fact]
    public void EveryDefinitionHasAnIdOfItsOwn()
    {
        using DefinitionLibraryTestsBuilder builder = new DefinitionLibraryTestsBuilder();
        builder.Tags.Declare("Item.Ale");
        DefinitionLibrary library = builder.Build();
        library.Read(Ale);

        Action again = () => library.Read(Ale);
        Action none = () => library.Read("{\"type\":\"item\",\"weight\":1}");

        again.Should().Throw<InvalidOperationException>();
        none.Should().Throw<JsonException>();
    }

    [Fact]
    public void AKindIsDeclaredOnce()
    {
        using DefinitionLibraryTestsBuilder builder = new DefinitionLibraryTestsBuilder();
        DefinitionLibrary library = builder.Build();

        Action declare = () => library.RegisterKind("item", builder.Json.ItemDefinition);

        declare.Should().Throw<InvalidOperationException>().WithMessage("*item*");
    }

    [Fact]
    public void ALibraryWithoutFilesReadsOnlyWhatItIsGiven()
    {
        DefinitionLibrary library = new DefinitionLibrary(null);

        Action load = () => library.LoadFolder("Items");

        load.Should().Throw<InvalidOperationException>();
    }

    public sealed class ItemDefinition : Definition
    {
        public int Weight;
    }

    public sealed class OtherDefinition : Definition
    {
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, IncludeFields = true)]
[JsonSerializable(typeof(DefinitionLibraryTests.ItemDefinition))]
public sealed partial class DefinitionLibraryTestsJson : JsonSerializerContext
{
}
