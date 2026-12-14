using Straylight.Engine.Services.Configuration;
using Straylight.Framework.Texts;

namespace Straylight.Framework.Tests.Texts;

public class TextManagerTests
{
    private const string Polish = "{\"culture\":\"pl\",\"texts\":{\"Item.Ale.Name\":{\"text\":\"Piwo\",\"source\":\"Ale\"},\"Hub.Close\":{\"text\":\"Zamknij\"}}}";
    private const string MorePolish = "{\"culture\":\"pl\",\"texts\":{\"Quest.Cellar.Name\":{\"text\":\"Klucz do piwnicy\"},\"Hub.Close\":{\"text\":\"Zamknij to\"}}}";

    [Fact]
    public void ATextInItsWrittenLanguageNeedsNoTable()
    {
        using TextManagerTestsBuilder builder = new TextManagerTestsBuilder();
        TextManager texts = builder.Build();
        LocalizedText ale = new LocalizedText("Item.Ale.Name", "Ale", null);

        texts.Get(ale).Should().Be("Ale");
        texts.Culture.Should().Be("en");
    }

    [Fact]
    public void ShowsTheChosenLanguagesWords()
    {
        using TextManagerTestsBuilder builder = new TextManagerTestsBuilder().WithFile("Localization/Polish.fvstrings", Polish);
        TextManager texts = builder.Build();
        texts.LoadTables("Localization");
        LocalizedText ale = new LocalizedText("Item.Ale.Name", "Ale", null);
        LocalizedText door = new LocalizedText("Item.Door.Name", "Door", null);
        int changes = 0;
        texts.CultureChanged += () => changes++;

        builder.Resources.Configuration.FindVariable(TextManager.CultureVariable)!.Set("pl");

        changes.Should().Be(1);
        texts.Get(ale).Should().Be("Piwo");
        texts.Get(door).Should().Be("Door");
    }

    [Fact]
    public void TablesOfOneLanguageAddUp()
    {
        using TextManagerTestsBuilder builder = new TextManagerTestsBuilder()
            .WithFile("Localization/A.fvstrings", Polish)
            .WithFile("Localization/B.fvstrings", MorePolish)
            .WithFile("Localization/Readme.txt", "words");
        builder.Resources.Configuration.Add(ConfigVariable.CreateText(TextManager.CultureVariable, "Language", "pl"));
        TextManager texts = builder.Build();

        texts.LoadTables("Localization");

        texts.Culture.Should().Be("pl");
        texts.Get("Quest.Cellar.Name").Should().Be("Klucz do piwnicy");
        texts.Get("Item.Ale.Name").Should().Be("Piwo");
        texts.Get("Hub.Close").Should().Be("Zamknij to");
    }

    [Fact]
    public void ATextDeclaredInCodeIsFoundByItsKey()
    {
        using TextManagerTestsBuilder builder = new TextManagerTestsBuilder();
        TextManager texts = builder.Build();

        texts.Declare(new LocalizedText("Hub.Close", "Close", "The hub's close button"));

        texts.Get("Hub.Close").Should().Be("Close");
        texts.Get("Hub.Open").Should().Be("Hub.Open");
    }

    [Fact]
    public void ReadsAStringTable()
    {
        StringTable table = StringTable.Read(Polish);

        table.Culture.Should().Be("pl");
        table.Count.Should().Be(2);
        table.TryGet("Hub.Close", out string close).Should().BeTrue();
        close.Should().Be("Zamknij");
        table.TryGet("Hub.Open", out string _).Should().BeFalse();
    }

    [Fact]
    public void ReadsAKeyedTextAsFilesWriteIt()
    {
        using System.Text.Json.JsonDocument document = System.Text.Json.JsonDocument.Parse("{\"key\":\"Item.Ale.Name\",\"text\":\"Ale\",\"note\":\"A drink\"}");
        using System.Text.Json.JsonDocument number = System.Text.Json.JsonDocument.Parse("3");

        LocalizedText text = LocalizedText.Read(document.RootElement);

        text.Key.Should().Be("Item.Ale.Name");
        text.Text.Should().Be("Ale");
        text.Note.Should().Be("A drink");
        text.IsEmpty.Should().BeFalse();
        LocalizedText.Read(number.RootElement).IsEmpty.Should().BeTrue();
    }
}
