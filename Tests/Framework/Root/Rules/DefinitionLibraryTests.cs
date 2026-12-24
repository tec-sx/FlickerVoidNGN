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
        library.Count.Should().Be(0);
    }

    [Fact]
    public void AFileThatNamesNoKindThrows()
    {
        using DefinitionLibraryTestsBuilder builder = new DefinitionLibraryTestsBuilder();
        DefinitionLibrary library = builder.Build();

        Action read = () => library.Read("""{ "id": "Quest.Cellar", "typ": "quest" }""");

        read.Should().Throw<System.Text.Json.JsonException>().WithMessage("*names no kind*");
    }

    [Fact]
    public void AFileMayHoldCommentsAndTrailingCommas()
    {
        using DefinitionLibraryTestsBuilder builder = new DefinitionLibraryTestsBuilder();
        Tag ale = builder.Tags.Declare("Item.Ale");
        DefinitionLibrary library = builder.Build();

        library.Read("{\n  // What the innkeeper pours.\n" + Ale.TrimStart().Substring(1).TrimEnd().TrimEnd('}') + ",\n}");

        library.Get<ItemDefinition>(ale).Id.Should().Be(ale);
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
    public void AKindDeclaredFirstMayReferToItself()
    {
        using DefinitionLibraryTestsBuilder builder = new DefinitionLibraryTestsBuilder();
        builder.Tags.Declare("Ring.Gold");
        builder.Tags.Declare("Ring.Silver");
        DefinitionLibrary library = builder.Build();
        library.Declare<RingDefinition>();
        library.RegisterKind("ring", builder.Json.RingDefinition);

        library.Read("""{ "type": "ring", "id": "Ring.Gold", "after": "Ring.Silver" }""");
        library.Read("""{ "type": "ring", "id": "Ring.Silver", "after": "Ring.Gold" }""");
        library.Resolve();

        RingDefinition gold = library.Get<RingDefinition>(builder.Tags.Get("Ring.Gold"));
        gold.After.Value!.After.Value.Should().BeSameAs(gold);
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

    [Fact]
    public void AKindWithAnExtensionOfItsOwnReadsItsFilesWithoutAType()
    {
        using DefinitionLibraryTestsBuilder builder = new DefinitionLibraryTestsBuilder()
            .WithFile("Data/Recipes/Stew.slrecipe", "{\"id\":\"Recipe.Stew\",\"minutes\":40}")
            .WithFile("Data/Ale.sldata", Ale);
        Tag stew = builder.Tags.Declare("Recipe.Stew");
        builder.Tags.Declare("Item.Ale");
        DefinitionLibrary library = builder.Build();
        library.RegisterKind("recipe", builder.Json.RecipeDefinition, ".slrecipe");

        int kept = library.LoadFolder("Data");

        kept.Should().Be(2);
        library.Get<RecipeDefinition>(stew).Minutes.Should().Be(40);
        library.FindKindByExtension(".slrecipe").Should().Be("recipe");
        library.FindKindByExtension(".sldata").Should().BeNull();
    }

    [Fact]
    public void AReferenceToADefinitionIsWrittenAsItsIdAndFoundOnceAllFilesAreRead()
    {
        using DefinitionLibraryTestsBuilder builder = new DefinitionLibraryTestsBuilder()
            .WithFile("Data/A/Stew.slrecipe", "{\"id\":\"Recipe.Stew\",\"minutes\":40,\"needs\":\"Item.Ale\",\"serves\":[\"Item.CellarKey\"]}")
            .WithFile("Data/B/Ale.sldata", Ale)
            .WithFile("Data/B/Key.sldata", Key);
        Tag stew = builder.Tags.Declare("Recipe.Stew");
        Tag ale = builder.Tags.Declare("Item.Ale");
        builder.Tags.Declare("Item.CellarKey");
        DefinitionLibrary library = builder.Build();
        library.RegisterKind("recipe", builder.Json.RecipeDefinition, ".slrecipe");

        library.LoadFolder("Data");

        RecipeDefinition recipe = library.Get<RecipeDefinition>(stew);
        recipe.Needs.Id.Should().Be(ale);
        recipe.Needs.Value.Should().BeSameAs(library.Get<ItemDefinition>(ale));
        recipe.Serves[0].Value!.Weight.Should().Be(1);
        library.Problems.Should().BeEmpty();
        string written = JsonSerializer.Serialize(recipe, builder.Json.RecipeDefinition);
        written.Should().Contain("\"needs\":\"Item.Ale\"");
    }

    [Fact]
    public void AReferenceToNoDefinitionIsAProblemAndStaysEmpty()
    {
        using DefinitionLibraryTestsBuilder builder = new DefinitionLibraryTestsBuilder()
            .WithFile("Data/Stew.slrecipe", "{\"id\":\"Recipe.Stew\",\"needs\":\"Item.Ale\"}");
        Tag stew = builder.Tags.Declare("Recipe.Stew");
        builder.Tags.Declare("Item.Ale");
        DefinitionLibrary library = builder.Build();
        library.RegisterKind("recipe", builder.Json.RecipeDefinition, ".slrecipe");

        library.LoadFolder("Data");

        library.Get<RecipeDefinition>(stew).Needs.Value.Should().BeNull();
        library.Problems.Should().ContainSingle().Which.Should().Contain("Item.Ale");
    }

    [Fact]
    public void ADefinitionWorksOutWhatItDerivesOnceItsReferencesAreFound()
    {
        using DefinitionLibraryTestsBuilder builder = new DefinitionLibraryTestsBuilder()
            .WithFile("Data/Stew.slrecipe", "{\"id\":\"Recipe.Stew\",\"minutes\":40,\"needs\":\"Item.Ale\"}")
            .WithFile("Data/Ale.sldata", Ale);
        Tag stew = builder.Tags.Declare("Recipe.Stew");
        builder.Tags.Declare("Item.Ale");
        DefinitionLibrary library = builder.Build();
        library.RegisterKind("recipe", builder.Json.RecipeDefinition, ".slrecipe");

        library.LoadFolder("Data");

        library.Get<RecipeDefinition>(stew).Load.Should().Be(80, "forty minutes of an ale of weight two");
    }

    [Fact]
    public void AKindGivesItsSchemaWithTheTagsAndIdsAFileCanName()
    {
        using DefinitionLibraryTestsBuilder builder = new DefinitionLibraryTestsBuilder();
        builder.Tags.Declare("Item.Ale");
        builder.Tags.Declare("Recipe.Stew");
        DefinitionLibrary library = builder.Build();
        library.RegisterKind("recipe", builder.Json.RecipeDefinition, ".slrecipe");
        library.Read(Ale);

        string schema = library.CreateSchema("recipe", builder.Tags).ToJsonString();

        using JsonDocument document = JsonDocument.Parse(schema);
        JsonElement lists = document.RootElement.GetProperty("definitions");
        lists.GetProperty("tag").GetProperty("enum").EnumerateArray().Select(tag => tag.GetString()).Should().Equal("Item", "Item.Ale", "Recipe", "Recipe.Stew");
        lists.GetProperty("item").GetProperty("enum").EnumerateArray().Select(tag => tag.GetString()).Should().Equal("Item.Ale");
        JsonElement properties = document.RootElement.GetProperty("properties");
        properties.GetProperty("id").GetProperty("$ref").GetString().Should().Be("#/definitions/tag");
        properties.GetProperty("needs").GetProperty("$ref").GetString().Should().Be("#/definitions/item");
        properties.GetProperty("serves").GetProperty("items").GetProperty("$ref").GetString().Should().Be("#/definitions/item");
        properties.GetProperty("minutes").GetProperty("minimum").GetDouble().Should().Be(1);
        properties.GetProperty("minutes").GetProperty("maximum").GetDouble().Should().Be(600);
        properties.GetProperty("picture").GetProperty("pattern").GetString().Should().Be("(\\.png)$");
        properties.GetProperty("type").GetProperty("const").GetString().Should().Be("recipe");
        properties.TryGetProperty("load", out JsonElement _).Should().BeFalse("a derived value is not written");
        document.RootElement.GetProperty("additionalProperties").GetBoolean().Should().BeFalse("the game tells a field it doesn't know");
    }

    public sealed class ItemDefinition : Definition
    {
        public int Weight;
    }

    public sealed class RecipeDefinition : Definition
    {
        [EditRange(1, 600)]
        public int Minutes = 10;

        public DefinitionRef<ItemDefinition> Needs = new DefinitionRef<ItemDefinition>();

        public DefinitionRef<ItemDefinition>[] Serves = Array.Empty<DefinitionRef<ItemDefinition>>();

        [EditFile(".png")]
        public string? Picture;

        [JsonIgnore]
        public int Load;

        public override void OnLoaded(DefinitionLibrary library)
        {
            if (Needs.Value is not null)
            {
                Load = Minutes * Needs.Value.Weight;
            }
        }
    }

    public sealed class RingDefinition : Definition
    {
        public DefinitionRef<RingDefinition> After = new DefinitionRef<RingDefinition>();
    }

    public sealed class OtherDefinition : Definition
    {
    }

    [Fact]
    public void TwoFilesWithOneIdAreBothNamed()
    {
        using DefinitionLibraryTestsBuilder builder = new DefinitionLibraryTestsBuilder()
            .WithFile("Items/Ale.sldata", Ale)
            .WithFile("Items/Beer.sldata", Ale);
        builder.Tags.Declare("Item.Ale");
        DefinitionLibrary library = builder.Build();

        int kept = library.LoadFolder("Items");

        kept.Should().Be(1);
        library.Problems.Should().ContainSingle().Which.Should().Match("Items/Beer.sldata*Item.Ale*Items/Ale.sldata*");
    }

    [Fact]
    public void AKindNoModuleDeclaredIsToldOnce()
    {
        using DefinitionLibraryTestsBuilder builder = new DefinitionLibraryTestsBuilder()
            .WithFile("Items/Cellar.sldata", Quest)
            .WithFile("Items/Attic.sldata", Quest);
        DefinitionLibrary library = builder.Build();

        library.LoadFolder("Items");

        library.Problems.Should().ContainSingle(problem => problem.Contains("'quest'"));
    }

    [Fact]
    public void AFileThatCannotBeReadIsLeftOutAndNamedAndTheRestIsRead()
    {
        using DefinitionLibraryTestsBuilder builder = new DefinitionLibraryTestsBuilder()
            .WithFile("Items/Ale.sldata", Ale)
            .WithFile("Items/Broken.sldata", "{ \"type\": \"item\", ")
            .WithFile("Items/Null.sldata", Ale.Replace("\"Item.Ale\"", "null"));
        builder.Tags.Declare("Item.Ale");
        DefinitionLibrary library = builder.Build();

        int kept = library.LoadFolder("Items");

        kept.Should().Be(1);
        library.Problems.Should().HaveCount(2);
        library.Problems.Should().Contain(problem => problem.StartsWith("Items/Broken.sldata is left out: "));
        library.Problems.Should().Contain(problem => problem.StartsWith("Items/Null.sldata is left out: "));
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, IncludeFields = true)]
[JsonSerializable(typeof(DefinitionLibraryTests.ItemDefinition))]
[JsonSerializable(typeof(DefinitionLibraryTests.RecipeDefinition))]
[JsonSerializable(typeof(DefinitionLibraryTests.RingDefinition))]
public sealed partial class DefinitionLibraryTestsJson : JsonSerializerContext
{
}
