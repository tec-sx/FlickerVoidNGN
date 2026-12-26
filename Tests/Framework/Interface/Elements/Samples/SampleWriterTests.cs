using System.Linq;
using System.Numerics;
using Straylight.Framework.Elements.Models;
using Straylight.Framework.Elements.Samples;
using Straylight.Framework.Elements.Tests.Models;

namespace Straylight.Framework.Elements.Tests.Samples;

/// <summary>Samples written of what a view shows: read again they show the same.</summary>
public sealed class SampleWriterTests
{
    private const string Page = """
        <Column model="Page">
          <Text text="{Title}"/>
          <Text text="{Weight:0.0} kg"/>
          <Text text="Full" visible="{IsFull}"/>
          <Text text="Hot" visible="{Mood == Hot}"/>
          <Each in="{Items}"><Row press="{Take}"><Text text="{Name}"/><Each in="{Marks}"><Text text="{.}"/></Each></Row></Each>
          <Text text="{Chosen.Name}"/>
          <Text text="{Owner.Name}"/>
          <Box size="{Room}"/>
          <Show model="{Bottom}" visible="{Bottom.IsLit}"/>
        </Column>
        """;

    private readonly ViewScreenTestsBuilder _builder = new ViewScreenTestsBuilder();

    private enum Mood
    {
        Cold,
        Hot,
    }

    [Fact]
    public void ASampleHoldsWhatTheViewReadsAndNoMore()
    {
        Write()["Page.slsample"].Should().Be("""
            {
              "Title": "Pockets",
              "Weight": 12.5,
              "IsFull": false,
              "Mood": "Hot",
              "Items": [ { "Name": "Ale \"Old\"", "Marks": [ "a", "b" ] }, { "Name": "Brød" } ],
              "Room": [30, 20],
              "Bottom": { "view": "Hud/Speed", "IsLit": true },
              "Chosen": "Items[1]",
              "Owner": { "Name": "Mira" },
            }

            """.ReplaceLineEndings("\n"));
    }

    [Fact]
    public void ReadAgainItShowsTheSame()
    {
        Dictionary<string, string> files = Write();
        string[] texts = _builder.Texts();

        foreach (KeyValuePair<string, string> file in files)
        {
            _builder.With(file.Key, file.Value);
        }

        _builder.Library.Reload([]);
        _builder.Screen.Close(_builder.View);
        _builder.Show(new SampleReader(_builder.Library).Read("Page.slview")!);

        files.Keys.Should().Equal("Page.slsample", "Hud/Speed.slsample");
        _builder.Texts().Should().Equal(texts).And.Contain("82 km/h").And.Contain("Hot").And.NotContain("Full");
        _builder.Library.Problems.Messages.Should().BeEmpty();
    }

    [Fact]
    public void AListOfAnotherModelIsWrittenThereAndAViewByTheNameItsTagSays()
    {
        _builder.With("Hud/Quiet.slview", """<Text model="Hint" text="{Label}"/>""").With("Hud/Loud.slview", """<Text model="Hint" text="{Label}!"/>""");
        ViewModel[] pages = [new TestModel().With("Title", "Map"), new TestModel().With("Title", "Items")];
        TestModel model = new TestModel()
            .With("Menu", new TestModel("Menu").With("Pages", pages).With("Page", pages[1]).With("Way", new ViewModel[] { pages[1] }))
            .With("Hint", new TestModel("Hint").With("Label", "Back"));
        _builder.Build(
            """
            <Column>
              <Pages in="{Menu.Pages}" shown="{Menu.Page}"><Text text="{Title}"/></Pages>
              <Each in="{Menu.Way}"><Text text="/ {Title}"/></Each>
              <Show model="{Hint}" view="Hud/Quiet.slview"/>
            </Column>
            """,
            model);
        SampleWriter writer = new SampleWriter(_builder.Library);

        writer.Write("Page.slview", model);

        writer.Files["Page.slsample"].Should().Be("""
            {
              "Hint": "Hud/Quiet",
              "Menu": { "Pages": [ { "Title": "Map" }, { "Title": "Items" } ], "Page": "Pages[1]", "Way": [ "Menu.Pages[1]" ] },
            }

            """.ReplaceLineEndings("\n"));
        writer.Files["Hud/Quiet.slsample"].Should().Contain("Back");
        _builder.With("Page.slsample", writer.Files["Page.slsample"]);
        _builder.Library.Reload([]);
        _builder.Screen.Close(_builder.View);
        _builder.Show(new SampleReader(_builder.Library).Read("Page.slview")!);
        _builder.Texts().Should().Contain("/ Items");
        _builder.Library.Problems.Messages.Should().BeEmpty();
    }

    [Fact]
    public void WhatIsReadOfAnItemElsewhereIsWrittenWithTheItem()
    {
        TestModel ale = new TestModel().With("Name", "Ale").With("Taste", "Bitter").With("Maker", null);
        TestModel mira = new TestModel().With("Name", "Mira").With("Best", ale);
        ale.With("Maker", mira);
        _builder.Build(
            """
            <Column>
              <Text text="{Chosen.Taste}"/>
              <Text text="{Chosen.Maker.Best.Name}"/>
              <Each in="{Items}"><Text text="{Name}"/></Each>
            </Column>
            """,
            new TestModel().With("Items", new ViewModel[] { ale }).With("Chosen", ale));
        SampleWriter writer = new SampleWriter(_builder.Library);

        writer.Write("Page.slview", _builder.View.Model!);

        writer.Files["Page.slsample"].Should().Be("""
            {
              "Items": [ { "Taste": "Bitter", "Maker": { "Best": "Items[0]" }, "Name": "Ale" } ],
              "Chosen": "Items[0]",
            }

            """.ReplaceLineEndings("\n"));
    }

    private Dictionary<string, string> Write()
    {
        _builder.With("Hud/Speed.slview", """<Text model="Speed" text="{Kilometers} km/h"/>""");
        TestModel ale = new TestModel().With("Name", "Ale \"Old\"").With("Marks", new[] { "a", "b" }).With("Take", () => { }).With("Secret", 7);
        TestModel bread = new TestModel().With("Name", "Brød").With("Marks", null).With("Take", () => { });
        TestModel model = new TestModel()
            .With("Title", "Pockets")
            .With("Weight", 12.5f)
            .With("IsFull", false)
            .With("Mood", Mood.Hot)
            .With("Items", new ViewModel[] { ale, bread })
            .With("Chosen", bread)
            .With("Owner", new TestModel().With("Name", "Mira"))
            .With("Room", new Vector2(30, 20))
            .With("Bottom", new TestModel("Speed").With("Kilometers", 82).With("IsLit", true));
        _builder.Build(Page, model);
        SampleWriter writer = new SampleWriter(_builder.Library);
        writer.Write("Page.slview", model);
        return writer.Files;
    }
}
