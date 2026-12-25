using System.Numerics;
using Straylight.Framework.Elements.Input;
using Straylight.Framework.Elements.Styles;
using Straylight.Framework.Elements.Tests.Models;
using Straylight.Framework.Elements.Tree;

namespace Straylight.Framework.Elements.Tests.Input;

/// <summary>The pointer and the keys act on the same elements, one of them in focus at a time.</summary>
public sealed class ViewScreenInputTests
{
    private const string Grid = """
        <Grid columns="3 * 100" rows="2 * 100" gap="10" holds-focus="true">
          <Button id="a"/><Button id="b"/><Button id="c"/><Button id="d"/><Button id="e"/><Button id="f"/>
        </Grid>
        """;

    private readonly ViewScreenTestsBuilder _screen = new ViewScreenTestsBuilder();
    private readonly List<string> _done = new List<string>();

    [Fact]
    public void ThePointerLightsWhatItIsOnAndAllAroundIt()
    {
        _screen.Build("""<Box><Row id="row" align="left top"><Button id="one" size="50"><Box id="in" size="20" fill="#FFFFFF"/></Button><Button id="two" size="50"/></Row></Box>""");

        _screen.Point("in");
        _screen.States("in").Should().Be(ElementStates.Hover);
        _screen.States("one").Should().Be(ElementStates.Hover | ElementStates.Focus | ElementStates.FocusWithin);
        _screen.States("row").Should().Be(ElementStates.Hover | ElementStates.FocusWithin);
        _screen.Screen.IsPointerOver.Should().BeTrue();

        _screen.Point("two");
        _screen.States("one").Should().Be(ElementStates.None);
        _screen.Focused.Should().Be("two");
        _screen.Screen.LeavePointer();
        _screen.States("row").Should().Be(ElementStates.FocusWithin);
        _screen.Screen.MovePointer(new Vector2(500, 400));
        _screen.States("row").Should().Be(ElementStates.None, "nothing keeps the focus here");
        _screen.Screen.IsPointerOver.Should().BeFalse();
    }

    [Fact]
    public void APressRunsWhatItBeganOnWhereItIsLetGoThere()
    {
        TestModel model = new TestModel().With("Take", Does("take")).With("Leave", Does("leave"));
        _screen.Build("""<Row align="left top"><Button id="take" size="50" press="{Take}"/><Button id="leave" size="50" press="{Leave}"/><Button id="off" size="50" press="{Take}" enabled="false"/></Row>""", model);

        _screen.Click("take");
        _screen.Click("off");
        _screen.Point("take");
        _screen.Screen.PressPointer();
        _screen.States("take").Should().HaveFlag(ElementStates.Pressed);
        _screen.Point("leave");
        _screen.Focused.Should().Be("take", "it is held");
        _screen.Screen.ReleasePointer();

        _done.Should().Equal("take");
        _screen.States("take").Should().NotHaveFlag(ElementStates.Pressed);
    }

    [Fact]
    public void AnItemsElementCanRunWhatTheListsModelDoesWithIt()
    {
        TestModel ale = new TestModel("Item").With("Id", "ale"), cap = new TestModel("Item").With("Id", "cap");
        TestModel model = new TestModel().With("Items", new List<TestModel> { ale, cap }).With("Pick", (Action<object?>)(item => _done.Add((string)((TestModel)item!)["Id"]!))).With("Focused", null);
        _screen.Build("""<Row align="left top" holds-focus="true" focused="{Focused}"><Each in="{Items}"><Row><Button size="50" press="{^Pick}"/></Row></Each></Row>""", model);
        model["Focused"].Should().BeSameAs(ale, "the first takes the focus as it shows");

        _screen.Screen.MovePointer(new Vector2(75, 25));
        _screen.Screen.PressPointer();
        _screen.Screen.ReleasePointer();

        _done.Should().Equal("cap");
        model["Focused"].Should().BeSameAs(cap);
    }

    [Fact]
    public void AnItemIsChosenByTheKeysOrAPressButNotAsThePointerPassesOverIt()
    {
        TestModel model = new TestModel().With("Items", new List<string> { "a", "b", "c" }).With("Focused", null).With("Chosen", null);
        _screen.Build("""<Row align="left top" holds-focus="true"><Row focused="{Focused}" chosen="{Chosen}"><Each in="{Items}"><Button size="50"/></Each></Row><Button id="use" size="50"/></Row>""", model);
        model["Chosen"].Should().Be("a", "the first takes the focus as it shows");

        _screen.Screen.MovePointer(new Vector2(75, 25));
        model["Focused"].Should().Be("b");
        model["Chosen"].Should().Be("a");

        _screen.Screen.PressPointer();
        _screen.Screen.ReleasePointer();
        model["Chosen"].Should().Be("b");

        _screen.Screen.Step(FocusDirectionType.Right);
        model["Chosen"].Should().Be("c");

        _screen.Screen.Step(FocusDirectionType.Right);
        _screen.Focused.Should().Be("use");
        model["Focused"].Should().Be("c", "what has the focus now is no item");
    }

    [Fact]
    public void TheKeysGoToWhatLiesThatWay()
    {
        _screen.Build(Grid);
        _screen.Focused.Should().Be("a");

        _screen.Step(FocusDirectionType.Right).Should().Be("b");
        _screen.Step(FocusDirectionType.Down).Should().Be("e");
        _screen.Step(FocusDirectionType.Left).Should().Be("d");
        _screen.Step(FocusDirectionType.Left).Should().Be("d");
        _screen.Step(FocusDirectionType.Up).Should().Be("a");
        _screen.Point("f");
        _screen.Step(FocusDirectionType.Up).Should().Be("c", "the pointer and the keys move one focus");
    }

    [Theory]
    [InlineData(FocusDirectionType.Down, "wide")]
    [InlineData(FocusDirectionType.Right, "tab")]
    public void WhatLiesStraightAheadComesBeforeWhatLiesNearerAside(FocusDirectionType direction, string expected)
    {
        _screen.Build("""
            <Box holds-focus="true">
              <Button id="from" first="true" align="left top" margin="100 0 0 100" size="50"/>
              <Button id="wide" align="left top" margin="300 0 0 0" width="600" height="40"/>
              <Button id="aside" align="left top" margin="400 0 0 200" size="50"/>
              <Button id="tab" align="left top" margin="110 0 0 700" size="50"/>
              <Button id="near" align="left top" margin="10 0 0 170" size="50"/>
            </Box>
            """);

        _screen.Step(direction).Should().Be(expected);
    }

    [Fact]
    public void WhatIsOfNoUseIsPassedAndSoIsAllInIt()
    {
        TestModel model = new TestModel().With("IsOn", false).With("Items", new List<string> { "x" });
        _screen.WithStyle(".text:disabled { width: 7; }").Build("""<Row holds-focus="true"><Button id="a" size="50"/><Row id="part" enabled="{IsOn}"><Button id="b" size="50"><Box id="text" class="text"/></Button><Each in="{Items}"><Button size="50"/></Each></Row><Button id="c" size="50"/></Row>""", model);

        _screen.States("b").Should().Be(ElementStates.Disabled);
        _screen.Layout("text").Width.Should().Be(7);
        _screen.Step(FocusDirectionType.Right).Should().Be("c");

        model["IsOn"] = true;
        _screen.Update();
        _screen.States("text").Should().Be(ElementStates.None);
        _screen.Step(FocusDirectionType.Left).Should().BeNull("the list's button has no id");
        _screen.Step(FocusDirectionType.Left).Should().Be("b");
    }

    [Fact]
    public void APartThatHoldsTheFocusKeepsItAndGivesItBack()
    {
        TestModel model = new TestModel().With("Asks", false).With("Yes", Does("yes"));
        _screen.Build("""
            <Box id="menu" holds-focus="true">
              <Row align="left top"><Button id="a" size="50"/><Button id="b" size="50"/></Row>
              <Row id="question" visible="{Asks}" holds-focus="true" align="center"><Button id="no" size="50"/><Button id="yes" first="true" size="50" press="{Yes}"/></Row>
            </Box>
            """, model);
        _screen.Step(FocusDirectionType.Right).Should().Be("b");

        model["Asks"] = true;
        _screen.Update();
        _screen.Focused.Should().Be("yes");
        _screen.Step(FocusDirectionType.Up).Should().Be("yes", "what lies behind is out of reach");
        _screen.Point("a");
        _screen.Focused.Should().Be("yes");
        _screen.Screen.PressPointer();
        _screen.Screen.ReleasePointer();
        _screen.Screen.Accept().Should().BeTrue();
        _done.Should().Equal("yes");

        model["Asks"] = false;
        _screen.Update();
        _screen.Focused.Should().Be("b");
    }

    [Fact]
    public void TheFocusIsWithThePartInFrontAsPartsThatHoldItChangePlaces()
    {
        TestModel first = new TestModel();
        TestModel second = new TestModel();
        TestModel model = new TestModel().With("Items", new List<TestModel> { first, second }).With("Focused", null);
        _screen.Build("""<Row focused="{Focused}"><Each in="{Items}"><Row holds-focus="true"><Button size="50"/></Row></Each></Row>""", model);
        model["Focused"].Should().BeSameAs(second);

        model["Items"] = new List<TestModel> { second, first };
        _screen.Update();
        model["Focused"].Should().BeSameAs(first);

        model["Items"] = new List<TestModel> { second };
        _screen.Update();
        model["Focused"].Should().BeSameAs(second);
    }

    [Fact]
    public void AViewThatClosesGivesTheFocusBackWhateverWentWithIt()
    {
        _screen.With("Over.slview", """<Row holds-focus="true"><Button id="over" size="50"/></Row>""")
            .With("Third.slview", """<Row holds-focus="true"><Button id="third" size="50"/></Row>""")
            .Build(Grid);
        _screen.Step(FocusDirectionType.Right);
        View over = _screen.Screen.Show("Over.slview", null, 1);
        _screen.Update();
        View third = _screen.Screen.Show("Third.slview", null, 2);
        _screen.Update();
        _screen.Focused.Should().Be("third");

        _screen.Screen.Close(over);
        _screen.Update();
        _screen.Focused.Should().Be("third");
        _screen.Screen.Close(third);
        _screen.Update();

        _screen.Focused.Should().Be("b");
    }

    [Fact]
    public void WhatGoesHandsTheFocusToTheNearest()
    {
        TestModel model = new TestModel().With("Items", new List<string> { "a", "b", "c", "d" });
        _screen.Build("""<Column holds-focus="true" focused="{Focused}" chosen="{Chosen}"><Each in="{Items}"><Button size="50"/></Each></Column>""", model.With("Focused", null).With("Chosen", null));
        _screen.Step(FocusDirectionType.Down);
        _screen.Step(FocusDirectionType.Down);
        model["Focused"].Should().Be("c");

        model["Items"] = new List<string> { "a", "b", "d" };
        _screen.Update();
        model["Focused"].Should().Be("d", "it lies where the other did");
        model["Chosen"].Should().Be("c", "nobody chose another");

        model["Items"] = new List<string> { "a", "b" };
        _screen.Update();
        model["Focused"].Should().Be("b");
    }

    [Fact]
    public void TheKeysCanDoOtherThanAPress()
    {
        TestModel model = new TestModel().With("Choose", Does("choose")).With("Use", Does("use"));
        _screen.Build("""<Box holds-focus="true"><Button id="cell" press="{Choose}" accept="{Use}" size="50"/></Box>""", model);

        _screen.Click("cell");
        _screen.Screen.Accept();

        _done.Should().Equal("choose", "use");
    }

    [Fact]
    public void WhatThrowsIsToldWithItsPlaceAndTheRestGoesOn()
    {
        TestModel model = new TestModel().With("Break", (Action)(() => throw new InvalidOperationException("no such door")));
        _screen.Build("""<Box><Button id="door" press="{Break}" size="50"/></Box>""", model);

        _screen.Click("door");

        _screen.Library.Problems.Messages.Should().ContainSingle().Which.Should().StartWith("Page.slview(1,").And.Contain("'Break' threw").And.Contain("no such door");
    }

    [Fact]
    public void WhatIsPressedMayTakeItselfAway()
    {
        TestModel model = new TestModel().With("Items", new List<string> { "a", "b" });
        model.With("Clear", (Action)(() => model["Items"] = new List<string>()));
        _screen.Build("""<Column id="list" align="left top" fill="#000000" holds-focus="true"><Each in="{Items}"><Button size="50" press="{^Clear}"/></Each></Column>""", model);
        _screen.Screen.MovePointer(new Vector2(25, 75));
        _screen.Screen.PressPointer();

        _screen.Screen.ReleasePointer();
        _screen.Update();

        _screen.Focused.Should().BeNull();
        _screen.Screen.Focus.Node.Should().Be(ElementTree.None);
        _screen.States("list").Should().Be(ElementStates.None);
    }

    [Fact]
    public void ThePointerFindsWhatIsTurnedGrownAndNotWhatIsCutOff()
    {
        _screen.Build("""
            <Box>
              <Box align="left top" margin="100 0 0 100" size="100" scale="2" origin="0 0"><Button id="grown" size="20" align="right bottom"/></Box>
              <Box align="left top" margin="0 0 0 600" size="50" clip="true"><Button id="cut" size="100" align="left top"/></Box>
            </Box>
            """);

        _screen.Screen.MovePointer(new Vector2(299, 299));
        _screen.Focused.Should().Be("grown");
        _screen.Screen.MovePointer(new Vector2(259, 259));
        _screen.Focused.Should().BeNull();
        _screen.Screen.MovePointer(new Vector2(649, 10));
        _screen.Focused.Should().Be("cut");
        _screen.Screen.MovePointer(new Vector2(651, 10));
        _screen.Focused.Should().BeNull();
    }

    [Fact]
    public void WhatMovesUnderAStillPointerIsLitButNotInFocus()
    {
        TestModel model = new TestModel().With("Place", 0f);
        _screen.Build("""<Box holds-focus="true"><Button id="other" first="true" align="right bottom" size="50"/><Button id="door" x="{Place}" align="left top" size="50"/></Box>""", model);
        _screen.Screen.MovePointer(new Vector2(225, 25));
        _screen.Focused.Should().Be("other");

        model["Place"] = 200f;
        _screen.Update();

        _screen.States("door").Should().Be(ElementStates.Hover);
        _screen.Focused.Should().Be("other");
    }

    [Fact]
    public void ActingAllocatesNothing()
    {
        _screen.Build(Grid);
        Vector2 a = _screen.Middle("a"), f = _screen.Middle("f");
        Act();

        Allocations.Least(Act).Should().Be(0);

        void Act()
        {
            for (int i = 0; i < 10; i++)
            {
                _screen.Screen.MovePointer(i % 2 == 0 ? a : f);
                _screen.Screen.PressPointer();
                _screen.Screen.ReleasePointer();
                _screen.Screen.Step((FocusDirectionType)(i % 4));
                _screen.Screen.Accept();
                _screen.Screen.Update(0.016f);
            }
        }
    }

    private Action Does(string what)
    {
        return () => _done.Add(what);
    }
}
