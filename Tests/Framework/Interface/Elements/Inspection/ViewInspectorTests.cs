using System.Linq;
using System.Numerics;
using Straylight.Framework.Elements.Inspection;
using Straylight.Framework.Elements.Styles;
using Straylight.Framework.Elements.Tests.Models;

namespace Straylight.Framework.Elements.Tests.Inspection;

/// <summary>Pointing at a view and being told what is there and which lines of which files make it look so.</summary>
public sealed class ViewInspectorTests
{
    private const string Page = """
        <Box id="page" class="page">
          <Column id="list" x="100">
            <Card class="wide" press="{Take}"><Text id="name" text="{Name}"/></Card>
          </Column>
          <Box id="cover"/>
        </Box>
        """;

    private readonly ViewScreenTestsBuilder _builder = new ViewScreenTestsBuilder();
    private readonly TestModel _model = new TestModel().With("Name", "Ale").With("Take", () => { });
    private ViewInspector _inspector = null!;

    [Fact]
    public void WhatShowsAtAPointIsFoundThroughWhatOnlyLiesOverIt()
    {
        Build();

        _inspector.Choose(_builder.Middle("card")).Should().BeTrue();

        _inspector.Report!.Name.Should().Be("Text#name");
        _inspector.Report.Around.Should().Equal("Button.card.wide#card", "Column#list", "Box.page#page");
        _inspector.Report.Readings.Should().ContainSingle().Which.Should().Match<ReportLine>(line => line.Name == "text=\"{Name}\"" && line.Value == "Ale");
        _inspector.Report.Size.Should().Be(_builder.Size("name"));
    }

    [Fact]
    public void WithNothingToSeeTheInnermostElementIsFound()
    {
        Build();

        _inspector.Choose(new Vector2(900, 400)).Should().BeTrue();
        _inspector.Report!.Name.Should().Be("Box#cover");

        _inspector.Choose(new Vector2(-10, 0)).Should().BeFalse();
        _inspector.Report.Should().BeNull();
    }

    [Fact]
    public void ItsBoxIsWhereItIsDrawnMovedAndAll()
    {
        Build();

        _inspector.Choose(_builder.Middle("card"));
        _inspector.GoOut(0);
        _inspector.TryGetBounds(out Vector2 least, out Vector2 most).Should().BeTrue();

        (least, most).Should().Be(_builder.Bounds("card"));
        least.X.Should().Be(100);
    }

    [Fact]
    public void ItsTagsStandWhereTheyAreWritten()
    {
        Build();

        ChooseCard();

        _inspector.Report!.Tags.Select(tag => $"{tag.Name} {tag.Path}:{tag.Line}").Should().Equal("Button Card.slview:1", "Card Page.slview:3");
    }

    [Fact]
    public void TheRuleWithTheLastWordComesFirstAndWhatItOverrulesIsMarked()
    {
        Build();

        ChooseCard();

        Tell().Should().Equal(
            "its tag Card.slview:1 | height: 40",
            "Card.wide Page.slstyle:3 | padding: 4",
            "Card Page.slstyle:2 | width: 300",
            "(.card:pressed Card.slstyle:3) | fill: $lit",
            ".card Card.slstyle:2 | size: 200 50 [padding: 10] fill: #202020");
    }

    [Fact]
    public void ARuleHoldsAsItsStateDoesAndAnElementCanBeHeldInOne()
    {
        Build();
        ChooseCard();

        _inspector.Held = ElementStates.Pressed;
        Update();

        Tell()[3].Should().Be(".card:pressed Card.slstyle:3 | fill: $lit");
        Tell()[4].Should().Be(".card Card.slstyle:2 | size: 200 50 [padding: 10] [fill: #202020]");
        _builder.Look("card").Fill.Red.Should().Be(255);
        _inspector.Report!.StateNames.Should().Be(":pressed");

        _inspector.Held = ElementStates.None;
        Update();
        _builder.Look("card").Fill.Red.Should().Be(32);
    }

    [Fact]
    public void WhatAModelSaysOfAStyleOverrulesTheRules()
    {
        _builder.WithStyle("Box { width: 30; height: 20; }").Build("""<Row><Box id="bar" width="{Share}" fill="#ffffff"/></Row>""", new TestModel().With("Share", 50));
        _inspector = new ViewInspector(_builder.Screen);

        _inspector.Choose(new Vector2(5, 5));

        Tell().Should().Equal("its tag Page.slview:1 | fill: #ffffff", "Box Page.slstyle:1 | [width: 30] height: 20");
        _inspector.Report!.Readings.Should().ContainSingle().Which.Value.Should().Be("50");
    }

    [Fact]
    public void ItKeepsToTheElementAsTheModelChangesAndAsFilesAreSaved()
    {
        Build();
        ChooseCard();
        ElementReport before = _inspector.Report!;

        Update();
        _inspector.Report.Should().BeSameAs(before);

        _model["Name"] = "Bread";
        Update();
        _inspector.Report.Should().NotBeSameAs(before);

        _builder.With("Card.slstyle", "$lit: #ff0000;\n.card { size: 80; fill: #202020; }");
        _builder.Library.Reload(["Card.slstyle"]);
        Update();
        _inspector.Report!.Name.Should().Be("Button.card.wide#card");
        _inspector.Report.Size.Y.Should().Be(40);
        _inspector.Report.Size.X.Should().Be(300);
    }

    private void Build()
    {
        _builder
            .With("Card.slview", """<Button id="card" class="card" height="40"><Slot/></Button>""")
            .With("Card.slstyle", "$lit: #ff0000;\n.card { size: 200 50; padding: 10; fill: #202020; }\n.card:pressed { fill: $lit; }")
            .WithStyle("Box { size: fill; }\nCard { width: 300; }\nCard.wide { padding: 4; }")
            .Build(Page, _model);
        _inspector = new ViewInspector(_builder.Screen);
    }

    private void ChooseCard()
    {
        _inspector.Choose(_builder.Middle("card"));
        _inspector.GoOut(0);
    }

    private void Update()
    {
        _builder.Update();
        _inspector.Update();
        _builder.Update();
        _inspector.Update();
    }

    /// <summary>The rules a line each: in brackets one that doesn't hold, and what is overruled.</summary>
    private string[] Tell()
    {
        return _inspector.Report!.Rules
            .Select(rule =>
            {
                string place = $"{rule.Name} {rule.Path}:{rule.Line}";
                string lines = string.Join(" ", rule.Lines.Select(line => line.IsOverruled ? $"[{line.Name}: {line.Value}]" : $"{line.Name}: {line.Value}"));
                return (rule.Holds ? place : $"({place})") + " | " + lines;
            })
            .Where(rule => !rule.StartsWith("Text"))
            .ToArray();
    }
}
