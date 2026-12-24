using System.Numerics;
using Straylight.Framework.Elements.Styles;
using Straylight.Framework.Elements.Tree;

namespace Straylight.Framework.Elements.Tests.Tree;

/// <summary>Elements find their places from their styles and the room they are given.</summary>
public sealed class ElementLayoutTests
{
    private readonly ElementLayoutTestsBuilder _page = new ElementLayoutTestsBuilder();

    [Fact]
    public void ABoxFillsItsRoomLessMarginAndPadding()
    {
        _page.Build("""<Box padding="10 20 30 40"><Box margin="1 2 3 4"/></Box>""");

        _page[0].Should().Be(new Vector4(0, 0, 1000, 500));
        _page[1].Should().Be(new Vector4(44, 11, 1000 - 20 - 40 - 2 - 4, 500 - 10 - 30 - 1 - 3));
    }

    [Theory]
    [InlineData("left top", 0, 0)]
    [InlineData("center", 450, 225)]
    [InlineData("right bottom", 900, 450)]
    [InlineData("center bottom", 450, 450)]
    public void WhatIsAlignedIsAsLargeAsItWants(string align, float x, float y)
    {
        _page.Build($"""<Box><Box align="{align}"><Box width="100" height="50"/></Box></Box>""");

        _page[1].Should().Be(new Vector4(x, y, 100, 50));
    }

    [Fact]
    public void ARowPutsOneAfterAnotherAndSharesTheRest()
    {
        _page.Build("""
            <Row gap="10">
              <Box width="100"/>
              <Box width="fill"/>
              <Box width="2fill" height="20" align="left center"/>
              <Box width="60"/>
            </Row>
            """);

        // 1000 - 160 - 30 = 810 in three shares.
        _page[1].Should().Be(new Vector4(0, 0, 100, 500));
        _page[2].Should().Be(new Vector4(110, 0, 270, 500));
        _page[3].Should().Be(new Vector4(390, 240, 540, 20));
        _page[4].Should().Be(new Vector4(940, 0, 60, 500));
    }

    [Theory]
    [InlineData("start", 0, 110)]
    [InlineData("center", 395, 505)]
    [InlineData("end", 790, 900)]
    [InlineData("between", 0, 900)]
    public void WhatNothingFillsIsJustified(string justify, float first, float second)
    {
        _page.Build($"""<Row gap="10" justify="{justify}"><Box width="100"/><Box width="100"/></Row>""");

        _page[1].X.Should().Be(first);
        _page[2].X.Should().Be(second);
    }

    [Fact]
    public void WhatIsHiddenAwayTakesNoRoomAndNoGap()
    {
        _page.Build("""<Column gap="10"><Box height="20"/><Box height="20" visible="false"/><Box height="20"/></Column>""");

        _page[3].Should().Be(new Vector4(0, 30, 1000, 20));
    }

    [Fact]
    public void AColumnIsAsHighAsItsContentWhereItIsAligned()
    {
        _page.Build("""
            <Box>
              <Column align="right top" padding="5" gap="3">
                <Box width="80" height="20"/>
                <Box height="10"/>
                <Box width="120" height="20" margin="1"/>
              </Column>
            </Box>
            """);

        _page[1].Should().Be(new Vector4(1000 - 132, 0, 132, 10 + 20 + 3 + 10 + 3 + 22));
        _page[3].Should().Be(new Vector4(1000 - 127, 28, 122, 10));
    }

    [Fact]
    public void ItemsSayWhereWhatLiesInThemStandsUnlessItSaysItself()
    {
        _page.Build("""<Row items="left center"><Box width="10" height="10"/><Box width="10" height="10" align="left bottom"/></Row>""");

        _page[1].Y.Should().Be(245);
        _page[2].Y.Should().Be(490);
    }

    [Fact]
    public void LimitsHoldWhateverTheRoom()
    {
        _page.Build("""<Box><Box max-width="300" min-height="600"/><Box align="left top" min-width="40" min-height="30"/></Box>""");

        _page[1].Should().Be(new Vector4(0, 0, 300, 600));
        _page[2].Should().Be(new Vector4(0, 0, 40, 30));
    }

    [Fact]
    public void APartIsOfTheWholeRoomEvenInARow()
    {
        _page.Build("""<Row><Box width="200"/><Box width="50%"/><Box width="25%" height="50%"/></Row>""");

        _page[2].Should().Be(new Vector4(200, 0, 500, 500));
        _page[3].Should().Be(new Vector4(700, 0, 250, 250));
    }

    [Fact]
    public void AWrapGoesOnBelowWhereTheNextDoesNotFit()
    {
        _page.WithSize(250, 500).Build("""
            <Wrap gap="10 20">
              <Box width="100" height="30"/><Box width="100" height="50"/><Box width="100" height="30"/>
            </Wrap>
            """);

        _page[2].Should().Be(new Vector4(110, 0, 100, 50));
        _page[3].Should().Be(new Vector4(0, 70, 100, 30));
    }

    [Fact]
    public void AGridHasColumnsOfALengthOfTheirContentAndOfTheRest()
    {
        _page.Build("""
            <Grid columns="200 fit fill 2fill" gap="10">
              <Box height="40"/><Box width="70"/><Box/><Box/>
              <Box column-span="2" height="25"/><Box row="2" column="4"/>
            </Grid>
            """);

        // 1000 - 200 - 70 - 30 = 700 in three shares.
        _page[1].Should().Be(new Vector4(0, 0, 200, 40));
        _page[2].Should().Be(new Vector4(210, 0, 70, 40));
        _page[3].X.Should().Be(290);
        _page[3].Z.Should().BeApproximately(700f / 3, 0.01f);
        _page[4].Z.Should().BeApproximately(1400f / 3, 0.01f);
        _page[5].Should().Be(new Vector4(0, 50, 280, 25));
        _page[6].X.Should().BeApproximately(290 + (700f / 3) + 10, 0.01f);
        _page[6].Y.Should().Be(50);
    }

    [Fact]
    public void AGridOfOneRowIsAsHighAsItsRoom()
    {
        _page.Build("""<Grid columns="300 fill"><Box/><Box/></Grid>""");

        _page[2].Should().Be(new Vector4(300, 0, 700, 500));
    }

    [Fact]
    public void RowsFillWhatTheOthersLeave()
    {
        _page.Build("""<Grid rows="fit fill 50"><Box height="30"/><Box/><Box/></Grid>""");

        _page[2].Should().Be(new Vector4(0, 30, 1000, 420));
        _page[3].Should().Be(new Vector4(0, 450, 1000, 50));
    }

    [Fact]
    public void AGridIsAsWideAsItsContentWhereItIsAligned()
    {
        _page.Build("""
            <Box><Grid align="left top" columns="fill fill" gap="10">
              <Box width="80" height="10"/><Box width="120" height="10"/><Box column-span="2" width="100" height="5"/>
            </Grid></Box>
            """);

        _page[1].Should().Be(new Vector4(0, 0, 250, 25));
        _page[3].X.Should().Be(130);
    }

    [Fact]
    public void OnlyWhatChangedIsLaidOutAgain()
    {
        _page.Build("""<Row><Column width="fill"><Box height="10"/><Box height="10"/></Column><Box width="100"/></Row>""");
        ElementTree tree = _page.Tree;
        tree.IsPaintStale = false;
        _page.Layout.Update(0, new Vector2(1000, 500));
        tree.IsPaintStale.Should().BeFalse("nothing changed");

        tree.Styles.Layouts[tree.StyleOf[2]].Height = 40;
        tree.MarkUnmeasured(2);
        _page.Layout.Update(0, new Vector2(1000, 500));

        _page[3].Y.Should().Be(40);
        tree.IsPaintStale.Should().BeTrue();
        tree.Flags[0].Should().Be(ElementFlags.None);
    }

    [Fact]
    public void RulesThatAlwaysHoldAreOneStyleAndOthersAreFoundOnce()
    {
        _page.WithStyle(".a { width: 10; &:hover { width: 20; } height: 5; &:checked { height: 6; } } Row:hover .a { width: 30; }")
            .Build("""<Row><Box class="a"/></Row>""");
        PlanNode box = _page.Tree.Plans[1];
        ViewPlan plan = _page.Tree.Blocks[0].View;

        _page[1].Z.Should().Be(10);
        box.AsksOthers.Should().BeTrue();
        _page.Tree.Plans[0].Watched.Should().Be(ElementStates.Hover);
        int hovered = plan.FindStyle(box, 1);
        _page.Tree.Styles.Layouts[hovered].Width.Should().Be(20);
        _page.Tree.Styles.Layouts[hovered].Height.Should().Be(5);
        plan.FindStyle(box, 1).Should().Be(hovered);
        _page.Tree.Styles.Layouts[plan.FindStyle(box, 0b111)].Width.Should().Be(30);
    }
}
