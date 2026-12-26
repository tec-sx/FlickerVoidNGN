using System.Numerics;
using Straylight.Framework.Elements.Styles;
using Straylight.Framework.Elements.Tests.Models;
using Straylight.Framework.Elements.Tree;
using Straylight.Framework.Painting.Shapes;

namespace Straylight.Framework.Elements.Tests;

/// <summary>What a style says of glows, cuts and patterns is painted, and what is new on the screen comes in as its style says.</summary>
public sealed class ViewEffectTests
{
    private readonly ViewScreenTestsBuilder _screen = new ViewScreenTestsBuilder();

    private PaintList List => _screen.Screen.List;

    [Theory]
    [InlineData("12 #FF0000", 0)]
    [InlineData("inside 12 #FF0000", 1)]
    public void AGlowLiesBehindItsBoxOrOverItInside(string glow, int place)
    {
        _screen.Build($"""<Box size="50" fill="#FFFFFF" glow="{glow}"/>""");

        List.ShapeCount.Should().Be(2);
        IsGlow(place).Should().BeTrue();
        IsGlow(1 - place).Should().BeFalse();
    }

    [Fact]
    public void ABoxWithNothingButAGlowIsPainted()
    {
        _screen.Build("""<Box size="50" glow="12 #FF0000"/>""");

        List.ShapeCount.Should().Be(1);
        IsGlow(0).Should().BeTrue();
    }

    [Fact]
    public void TheGlowOfATextIsThatOfItsLettersAndAllOfItBehindThem()
    {
        _screen.Build("""<Text text="Inn" glow="6 #FF0000"/>""");

        List.ShapeCount.Should().Be(6);
        Enumerable.Range(0, 6).Select(IsGlow).Should().Equal(true, true, true, false, false, false);
    }

    [Fact]
    public void AGlowCanBeInTheColourOfTheWords()
    {
        _screen.Build("""<Column color="#102030"><Box size="50" glow="12 text 50%"/></Column>""");

        List.Shapes[0].Fill.Should().Be(new PaintColor(0x80302010).Packed);
    }

    [Fact]
    public void ACutIsOfTheElementAndOfAllInIt()
    {
        _screen.Build("""<Box size="50" fill="#FFFFFF" reveal="50%"><Box size="20" fill="#000000"/></Box>""");

        List.ClipCount.Should().Be(1);
        List.ShapeCount.Should().Be(2);
        GroupOf(0).Should().Be(GroupOf(1));
        List.Groups[GroupOf(0)].Clip.Should().NotBe(List.Groups[0].Clip);
    }

    [Fact]
    public void WhatIsCutStillStopsThePointerAsItsWholeBox()
    {
        _screen.Build("""<Box><Box align="left top" size="100 20" fill="#FFFFFF" reveal="10%"/></Box>""");

        _screen.Screen.IsOverView(new Vector2(90, 10)).Should().BeTrue();
        _screen.Screen.IsOverView(new Vector2(110, 10)).Should().BeFalse();
    }

    [Fact]
    public void AModelSaysHowMuchOfACutThereIs()
    {
        TestModel model = new TestModel().With("Share", 0.25f).With("Cost", 3).With("Turn", 90f);
        _screen.WithStyle(".ring { sweep: 200 400; } .bar { segments: 10 4 lean 20; reveal: 100% 90; }")
            .Build("""<Row><Box id="ring" class="ring" sweep="{Share:0%}"/><Box id="hand" sweep="{Turn}"/><Box id="bar" class="bar" segments="{Cost}" reveal="{Share}"/></Row>""", model);

        PaintCut ring = _screen.Look("ring").Cut;
        ring.SweepFrom.Should().Be(200);
        ring.SweepTo.Should().Be(250);
        PaintCut hand = _screen.Look("hand").Cut;
        new[] { hand.SweepFrom, hand.SweepTo }.Should().Equal(0, 90);
        PaintCut bar = _screen.Look("bar").Cut;
        bar.Segments.Should().Be(3);
        new[] { bar.Gap, bar.Lean, bar.Reveal, bar.RevealTurn }.Should().Equal(4, 20, 0.25f, 90);

        model["Turn"] = new Vector2(30, 60);
        _screen.Update();
        hand = _screen.Look("hand").Cut;
        new[] { hand.SweepFrom, hand.SweepTo }.Should().Equal(30, 60);
    }

    [Fact]
    public void AModelSaysHowFarAGlowReachesOrItsColour()
    {
        TestModel model = new TestModel().With("Reach", 9f).With("Tint", "#0000FF");
        _screen.WithStyle(".lamp { glow: 2 3 12 #FF0000; }")
            .Build("""<Row><Box id="a" class="lamp" glow="{Reach}"/><Box id="b" class="lamp" glow="{Tint}"/></Row>""", model);

        _screen.Look("a").Glow.Reach.Should().Be(9);
        _screen.Look("a").Glow.Offset.Should().Be(Vector2.Zero);
        _screen.Look("a").Glow.Color.Red.Should().Be(255);
        _screen.Look("b").Glow.Reach.Should().Be(12);
        _screen.Look("b").Glow.Offset.Should().Be(new Vector2(2, 3));
        _screen.Look("b").Glow.Color.Blue.Should().Be(255);
    }

    [Fact]
    public void WhatIsNewComesInAsItsStyleSays()
    {
        TestModel model = new TestModel().With("IsOpen", false);
        _screen.WithStyle(".card { transition: 1s; &:new { opacity: 0; y: 20; transition: 0.04s even; } }")
            .Build("""<Column><Box id="card" class="card" size="50" fill="#FFFFFF" visible="{IsOpen}"/></Column>""", model);
        model["IsOpen"] = true;
        _screen.Update();
        _screen.Look("card").Opacity.Should().Be(0);

        _screen.Update(0.02f);
        _screen.Look("card").Opacity.Should().BeApproximately(0.5f, 0.01f);
        _screen.Look("card").Offset.Y.Should().BeApproximately(10, 0.1f);
        _screen.Update(0.02f);
        _screen.Look("card").Opacity.Should().Be(1);
        _screen.States("card").Should().Be(ElementStates.None);

        // Gone and back, it is new again.
        model["IsOpen"] = false;
        _screen.Update();
        model["IsOpen"] = true;
        _screen.Update();
        _screen.Look("card").Opacity.Should().Be(0);
    }

    [Fact]
    public void ItemsComeInOneAfterAnother()
    {
        TestModel[] items = Enumerable.Range(0, 3).Select(i => new TestModel()).ToArray();
        TestModel model = new TestModel().With("Items", new List<TestModel>(items));
        _screen.WithStyle("Text:new { opacity: 0; transition: 0.02s even after 0.02s each 0.04s; }")
            .Build("""<Column id="all"><Each in="{Items}"><Row><Text text="A"/></Row></Each></Column>""", model);

        Opacities().Should().Equal(0, 0, 0);
        _screen.Update();
        int version = List.Version;
        _screen.Update(0.02f);
        List.Version.Should().Be(version, "while all wait there is nothing to paint");
        _screen.Update(0.02f);
        Opacities().Should().Equal(1, 0, 0);
        _screen.Update(0.04f);
        Opacities().Should().Equal(1, 1, 0);
        _screen.Update(0.04f);
        Opacities().Should().Equal(1, 1, 1);
        _screen.Screen.Styler.MotionCount.Should().Be(0);

        // One that joins them waits as long as its place in the list says.
        model["Items"] = new List<TestModel> { items[0], new TestModel(), items[1], items[2] };
        _screen.Update();
        Opacities().Should().Equal(1, 0, 1, 1);
        _screen.Update();
        _screen.Update(0.05f);
        Opacities().Should().Equal(1, 0, 1, 1);
        _screen.Update(0.04f);
        Opacities().Should().Equal(1, 1, 1, 1);
    }

    [Fact]
    public void WhatLiesInSomethingNewCanComeInWithIt()
    {
        _screen.WithStyle(".card:new Text { x: 30; transition: 0.04s even; }")
            .Build("""<Column class="card"><Text id="name" text="Ale"/></Column>""");

        _screen.Look("name").Offset.X.Should().Be(30);
        _screen.Update(0.02f);
        _screen.Look("name").Offset.X.Should().BeApproximately(15, 0.1f);
    }

    [Fact]
    public void AChangeWaitsAsItsStyleSays()
    {
        TestModel model = new TestModel().With("IsOn", false);
        _screen.WithStyle(".lamp { opacity: 0.5; transition: none after 0.04s; &.on { opacity: 1; } }".Replace("none after", "0s after"))
            .Build("""<Box id="lamp" class="lamp" class.on="{IsOn}"/>""", model);

        model["IsOn"] = true;
        _screen.Update();
        _screen.Update(0.02f);
        _screen.Look("lamp").Opacity.Should().Be(0.5f);
        _screen.Update(0.03f);
        _screen.Look("lamp").Opacity.Should().Be(1);
    }

    [Fact]
    public void WhatIsNewMovesNothingAroundIt()
    {
        _screen.WithStyle(".card:new { width: 20; }").Build("""<Box class="card"/>""");

        _screen.Library.Problems.Messages.Should().ContainSingle().Which.Should().Contain("Page.slstyle(1,").And.Contain(":new says how an element is drawn");
    }

    private bool IsGlow(int shape) => (List.Shapes[shape].Kind & ShapeRecord.GlowBit) != 0;

    private int GroupOf(int shape) => (int)(List.Shapes[shape].Kind >> ShapeRecord.GroupShift);

    private float[] Opacities()
    {
        List<float> opacities = new List<float>();
        ElementTree tree = _screen.Tree;
        int root = _screen.Node("all");
        for (int node = root; node != ElementTree.None; node = tree.GetNextInside(node, root))
        {
            if (tree.Plans[node].Type == Straylight.Framework.Elements.Templates.ElementType.Text)
            {
                opacities.Add(tree.Styles.Looks[tree.StyleOf[node]].Opacity);
            }
        }

        return opacities.ToArray();
    }
}
