using System.Linq;
using System.Numerics;
using Straylight.Framework.Elements.Samples;

namespace Straylight.Framework.Elements.Tests.Samples;

/// <summary>What a view shows without the game: its sample's values, or stand-ins where there is no sample.</summary>
public sealed class SampleReaderTests
{
    private const string Items = """
        <Column model="ItemsPage">
          <Text id="title" text="{Title}"/>
          <Text id="weight" text="{Weight:0.0} kg"/>
          <Text id="full" text="Full" visible="{IsFull}"/>
          <Text id="person" text="Person" visible="{Kind == Person}"/>
          <Each in="{Items}"><Text text="{Name} x{Count}"/></Each>
          <Text id="chosen" text="{Chosen.Name}"/>
        </Column>
        """;

    private ViewScreenTestsBuilder _builder = new ViewScreenTestsBuilder();

    [Fact]
    public void AViewShowsWhatItsSampleSays()
    {
        Show(Items, """
            {
              // Comments and trailing commas are allowed, as in every file.
              "Title": "Pockets", "Weight": 12.5, "IsFull": true, "Kind": "Person",
              "Items": [ { "Name": "Ale", "Count": 3 }, { "Name": "Bread", "Count": 1 } ],
              "Chosen": "Items[1]",
            }
            """);

        _builder.Texts().Should().Equal("Pockets", "12.5 kg", "Full", "Person", "Ale x3", "Bread x1", "Bread");
        _builder.Library.Problems.Messages.Should().BeEmpty();
    }

    [Fact]
    public void WhatASampleLeavesOutIsNothing()
    {
        Show(Items, """{ "Title": "Pockets" }""");

        _builder.Texts().Should().Equal("Pockets", " kg", "");
        _builder.Library.Problems.Messages.Should().BeEmpty();
    }

    [Fact]
    public void WithNoSampleAViewShowsTheNamesOfWhatItReads()
    {
        Show(Items, null);

        _builder.Texts().Should().Equal("Title", "1.0 kg", "Full", "Person", "Name xCount", "Name xCount", "Name xCount", "Name");
        _builder.Library.Problems.Messages.Should().BeEmpty();
    }

    [Fact]
    public void PagesShowTheOneTheSampleNamesOrTheFirst()
    {
        const string pages = """<Pages in="{Pages}" shown="{Page}"><Text text="{Title}"/></Pages>""";

        Show(pages, null);
        _builder.Texts().Should().Equal("Title");

        _builder = new ViewScreenTestsBuilder();
        Show(pages, """{ "Pages": [ { "Title": "Items" }, { "Title": "Map" } ], "Page": "Pages[1]" }""");
        _builder.Texts().Should().Equal("Map");
    }

    [Fact]
    public void AModelShownByAViewOfItsOwnIsNamedByThatView()
    {
        _builder.With("Hud/Speed.slview", """<Text model="Speed" text="{Kilometers} km/h"/>""");
        _builder.With("Hud/Speed.slsample", """{ "Kilometers": 82 }""");
        Show("""<Column><Show model="{Bottom}"/><Show model="{Top}" visible="{Top.IsLit}"/><Each in="{Parts}"><Show model="{.}"/></Each></Column>""", """
            { "Bottom": "Hud/Speed", "Top": { "view": "Hud/Speed", "IsLit": true }, "Parts": [ "Hud/Speed", "Hud/Speed" ] }
            """);

        _builder.Texts().Should().Equal(Enumerable.Repeat("82 km/h", 4));
        _builder.Library.Problems.Messages.Should().BeEmpty();
    }

    [Fact]
    public void AListOfTextsAPointAndAColorAreReadToo()
    {
        Show("""<Column><Each in="{Lines}"><Text text="{.}"/></Each><Box id="box" size="{Room}" fill="{Tint}"/></Column>""", """
            { "Lines": [ "One", "Two" ], "Room": [ 30, 20 ], "Tint": "#ff0000" }
            """);

        _builder.Texts().Should().Equal("One", "Two");
        _builder.Size("box").Should().Be(new Vector2(30, 20));
        _builder.Look("box").Fill.Red.Should().Be(255);
    }

    [Theory]
    [InlineData("{ \"Title\": \"A\",\n  \"Wieght\": 2 }", "Page.slsample(2,3): 'Wieght' is read nowhere in Page.slview.")]
    [InlineData("{ \"Title\": \"A\",\n  \"Weight\" 2 }", "Page.slsample(2,12): this is no JSON*")]
    [InlineData("{ \"Items\": [],\n \"Chosen\": \"Items[2]\" }", "Page.slsample(2,2): 'Items[2]' is nothing the sample gives*")]
    public void WhatIsWrongInASampleIsToldWithItsPlace(string sample, string problem)
    {
        Show(Items, sample);

        _builder.Library.Problems.Messages.Should().ContainSingle().Which.Should().Match(problem);
        _builder.Library.Problems.GetPlace(0)!.Line.Should().Be(2);
    }

    [Fact]
    public void WhatAViewRunsIsToldAndWhatItSetsIsKept()
    {
        Show("""
            <Column>
              <Button id="take" press="{Take}" size="50"/>
              <Slider id="loud" value="{Loudness}" least="0" most="100" size="100 20"><Box part="track" size="fill"/></Slider>
            </Column>
            """, """{ "Loudness": 20 }""");

        _builder.Click("take");
        _builder.Click("loud");

        _reader.Ran.Should().Be("Take");
        _reader.Runs.Should().Be(1);
        _sample.Get(_sample.ModelType.Find("Loudness")).Number.Should().BeApproximately(50, 1);
    }

    private SampleReader _reader = null!;
    private SampleModel _sample = null!;

    private void Show(string view, string? sample)
    {
        if (sample != null)
        {
            _builder.With("Page.slsample", sample);
        }

        _builder.Build(view, null);
        _builder.Screen.Close(_builder.View);
        _builder.Library.Problems.Clear();
        _reader = new SampleReader(_builder.Library);
        _sample = _reader.Read("Page.slview")!;
        _builder.Show(_sample);
    }
}
