using System.Numerics;
using Straylight.Framework.Elements.Styles;
using Straylight.Framework.Elements.Tests.Models;
using Straylight.Framework.Elements.Tree;
using Straylight.Framework.Painting.Shapes;

namespace Straylight.Framework.Elements.Tests;

/// <summary>Views show what their models say, and only what changed is worked out again.</summary>
public sealed class ViewScreenTests
{
    private readonly ViewScreenTestsBuilder _screen = new ViewScreenTestsBuilder();

    private enum Kind
    {
        Thing,
        Person,
    }

    [Fact]
    public void TextsArePutTogetherFromWordsAndValues()
    {
        TestModel model = new TestModel().With("Name", "Ale").With("Count", 3).With("Weight", 0.25f).With("Kind", Kind.Person).With("None", null);

        _screen.Build("""<Column><Text text="{Name} x{Count}"/><Text text="{Weight:0.0} kg {Weight}"/><Text text="{Kind}{None}"/><Text text="@Item.Ale"/></Column>""", model);

        _screen.Texts().Should().Equal("Ale x3", "0.3 kg 0.25", "Person", "Item.Ale");
        _screen.Library.Problems.Messages.Should().BeEmpty();
    }

    [Fact]
    public void AViewIsWrittenAsWhatItShowsAnElementALine()
    {
        TestModel model = new TestModel().With("Name", "Ale").With("IsSold", false);
        _screen.Build("""
            <Box class="card" size="200 100" align="left top"><Text size="50 20" align="left top" margin="4 0 0 8" text="{Name}"/><Text text="sold" visible="{IsSold}"/></Box>
            """, model);

        string shown = _screen.Screen.Describe(_screen.Screen.Views[0]);

        shown.Should().Be("Box.card 0 0 200 100\n  Text 8 4 50 20 \"Ale\"\n");
    }

    [Fact]
    public void AChangeOfAModelIsReadOnceItSaysSo()
    {
        TestModel model = new TestModel().With("Name", "Ale");
        _screen.Build("""<Text text="{Name}"/>""", model);
        int reads = model.Reads;

        _screen.Update();
        model.Reads.Should().Be(reads, "nothing changed");
        model["Name"] = "Bread";
        _screen.Update();

        _screen.Texts().Should().Equal("Bread");
        model.Reads.Should().Be(reads + 1);
    }

    [Fact]
    public void AModelThatChangesAsItIsReadHoldsNothingUpAndIsTold()
    {
        RestlessModel model = new RestlessModel();

        _screen.Build("""<Text id="a" text="{Count}"/>""", model);
        int before = model.Count;
        _screen.Update();

        model.Count.Should().BeInRange(before + 1, before + 100);
        _screen.Texts().Should().Equal(model.Count.ToString());
        _screen.Library.Problems.Messages.Should().ContainSingle(message => message.Contains("each time it is read"));
    }

    [Fact]
    public void AModelInAModelIsFollowedWhereItGoes()
    {
        TestModel first = new TestModel().With("Name", "Inn");
        TestModel second = new TestModel().With("Name", "Yard");
        TestModel model = new TestModel().With("Place", first);
        _screen.Build("""<Column><Text text="{Place.Name}"/><Text text="none" visible="{!Place}"/></Column>""", model);

        first["Name"] = "The inn";
        _screen.Update();
        _screen.Texts().Should().Equal("The inn");
        model["Place"] = second;
        _screen.Update();
        _screen.Texts().Should().Equal("Yard");
        model["Place"] = null;
        _screen.Update();
        _screen.Texts().Should().Equal("", "none");
    }

    [Fact]
    public void AListKeepsTheElementsOfItemsThatStay()
    {
        TestModel a = Item("A"), b = Item("B"), c = Item("C"), d = Item("D");
        TestModel model = new TestModel().With("Title", "Bag").With("Items", new List<TestModel> { a, b, c });
        _screen.Build("""<Column><Each in="{Items}"><Row><Text text="{Name}"/><Text text="{^Title}"/></Row></Each><Text text="end"/></Column>""", model);
        _screen.Texts().Should().Equal("A", "Bag", "B", "Bag", "C", "Bag", "end");
        int nodeOfC = NodeOf("C");

        model["Items"] = new List<TestModel> { c, d, a };
        model["Title"] = "Box";
        _screen.Update();

        _screen.Texts().Should().Equal("C", "Box", "D", "Box", "A", "Box", "end");
        NodeOf("C").Should().Be(nodeOfC);
        _screen.Tree.Count.Should().Be(3 + (3 * 3));
        float[] tops = Enumerable.Range(0, 4).Select(i => _screen.Tree.Positions[ChildOf(i)].Y).ToArray();
        tops.Should().BeInAscendingOrder().And.OnlyHaveUniqueItems();
    }

    [Fact]
    public void WhatALineOfAListTakesCountsAsItChanges()
    {
        TestModel item = new TestModel("Item").With("Name", "a").With("IsShown", false);
        TestModel model = new TestModel().With("Items", new List<TestModel> { item });
        _screen.Build("""<Box><Row id="row" align="right top"><Each in="{Items}"><Row visible="{IsShown}"><Text text="{Name}"/></Row></Each></Row></Box>""", model);
        _screen.Size("row").X.Should().Be(0);

        item["IsShown"] = true;
        _screen.Update();
        float narrow = _screen.Size("row").X;
        narrow.Should().BeGreaterThan(0);

        item["Name"] = "a longer name";
        _screen.Update();
        _screen.Size("row").X.Should().BeGreaterThan(narrow * 3);
    }

    [Fact]
    public void AListOfTextsShowsEachAndAnEmptyOneNothing()
    {
        TestModel model = new TestModel().With("Lines", new List<string> { "one", "two", "one" });
        _screen.Build("""<Column><Each in="{Lines}"><Text text="{.}!"/></Each></Column>""", model);
        _screen.Texts().Should().Equal("one!", "two!", "one!");

        model["Lines"] = new List<string>();
        _screen.Update();

        _screen.Texts().Should().BeEmpty();
        _screen.Tree.Count.Should().Be(2);
    }

    [Fact]
    public void ListsLieInLists()
    {
        TestModel first = Item("Work").With("Keys", new List<string> { "E", "F" });
        TestModel second = Item("Drink").With("Keys", new List<string> { "Q" });
        TestModel model = new TestModel().With("Offers", new List<TestModel> { first, second });

        _screen.Build("""<Column><Each in="{Offers}"><Each in="{Keys}"><Text text="{^Name} {.}"/></Each></Each></Column>""", model);
        _screen.Texts().Should().Equal("Work E", "Work F", "Drink Q");

        second["Keys"] = new List<string> { "Q", "R" };
        _screen.Update();
        _screen.Texts().Should().Equal("Work E", "Work F", "Drink Q", "Drink R");
    }

    [Fact]
    public void WhatIsNotShownIsNotMadeUntilItIs()
    {
        TestModel item = Item("A");
        TestModel model = new TestModel().With("IsOpen", false).With("Items", new List<TestModel> { item });
        _screen.Build("""<Column><Column visible="{IsOpen}"><Each in="{Items}"><Text text="{Name}"/></Each></Column></Column>""", model);
        item.Reads.Should().Be(0);

        model["IsOpen"] = true;
        _screen.Update();

        _screen.Texts().Should().Equal("A");
        item.Reads.Should().Be(1);
    }

    [Fact]
    public void AModelIsShownByTheViewMadeForIt()
    {
        TestModel book = new TestModel("Game.Book").With("Name", "Atlas");
        TestModel coin = new TestModel("Game.Coin").With("Worth", 5);
        TestModel model = new TestModel().With("Thing", book);
        _screen.With("Things/Book.slview", """<Row model="Game.Book"><Text text="{Name}"/></Row>""")
            .With("Things/Coin.slview", """<Row model="Game.Coin"><Text text="{Worth} gold"/></Row>""")
            .Build("""<Box><Show model="{Thing}"/></Box>""", model);
        _screen.Texts().Should().Equal("Atlas");

        model["Thing"] = coin;
        _screen.Update();
        _screen.Texts().Should().Equal("5 gold");
        model["Thing"] = null;
        _screen.Update();

        _screen.Texts().Should().BeEmpty();
        _screen.Tree.Count.Should().Be(2);
    }

    [Fact]
    public void AModelSaysOfAStyleOverWhatTheRulesDo()
    {
        TestModel model = new TestModel().With("Wide", 120f).With("Tint", new PaintColor(10, 20, 30, 255)).With("Side", null).With("IsOff", false);
        _screen.WithStyle(".bar { width: 50; height: 10; fill: #FF0000; align: left top; &.off { height: 4; } }")
            .Build("""<Box><Box id="bar" class="bar" class.off="{IsOff}" width="{Wide}" fill="{Tint}" align="{Side}"/></Box>""", model);
        _screen.Layout("bar").Width.Should().Be(120);
        _screen.Look("bar").Fill.Should().Be(new PaintColor(10, 20, 30, 255));
        _screen.Layout("bar").AlignAcross.Should().Be(StyleAlignType.Start);

        model["IsOff"] = true;
        model["Wide"] = null;
        model["Side"] = "center";
        _screen.Update();

        _screen.Layout("bar").Height.Should().Be(4);
        _screen.Layout("bar").Width.Should().Be(50, "a model that says nothing leaves it to the rules");
        _screen.Layout("bar").AlignAcross.Should().Be(StyleAlignType.Center);
        _screen.Tree.Sizes[_screen.Node("bar")].Should().Be(new Vector2(50, 4));
    }

    [Fact]
    public void AnythingGivenShowsAndNothingHides()
    {
        TestModel model = new TestModel().With("Name", "Ale").With("Thing", Item("A")).With("Count", 0).With("Items", new List<TestModel>());

        _screen.Build("""<Column><Text text="1" visible="{Name}"/><Text text="2" visible="{Thing}"/><Text text="3" visible="{Count}"/><Text text="4" visible="{Items}"/></Column>""", model);
        _screen.Texts().Should().Equal("1", "2");

        model["Name"] = null;
        model["Thing"] = null;
        model["Count"] = 2;
        model["Items"] = new List<TestModel> { Item("B") };
        _screen.Update();
        _screen.Texts().Should().Equal("3", "4");
    }

    [Fact]
    public void WordsOfAnElementAreThoseOfTheTextsInIt()
    {
        TestModel model = new TestModel().With("IsBig", false);
        _screen.WithStyle(".card { color: #FF0000; font-size: 30; &.big { font-size: 40; } } Text { font-size: 10; } .plain { font-size: 12; }")
            .With("Theme2.slstyle", string.Empty)
            .Build("""<Column class="card" class.big="{IsBig}"><Text id="own" class="plain" text="a"/><Box><Icon name="No"/></Box></Column>""", model);

        _screen.Tree.Texts.Rows[0].Style.Size.Should().Be(12);
        _screen.Tree.Texts.Rows[0].Style.Color.Should().Be(new PaintColor(255, 0, 0, 255));
        _screen.Library.Problems.Messages.Should().ContainSingle().Which.Should().Contain("Page.slview(1,").And.Contain("no icon 'No'");
    }

    [Fact]
    public void AWordsColourPaintsTheLineAroundThem()
    {
        _screen.WithStyle(".cap { line: 1 text 50%; } .ink { color: #0A0B0C; }").Build("""<Row class="ink"><Box class="cap" size="10"/></Row>""");

        _screen.Screen.List.Shapes[0].Line.Should().Be(new PaintColor(10, 11, 12, 128).Packed);
    }

    [Fact]
    public void AnElementsStatesReachWhatLiesInIt()
    {
        _screen.WithStyle(".mark { width: 10; } .row:hover .mark { width: 20; }")
            .Build("""<Column><Row class="row" id="row"><Box id="mark" class="mark"/></Row></Column>""");
        _screen.Tree.Sizes[_screen.Node("mark")].X.Should().Be(10);

        _screen.Screen.Styler.SetStates(_screen.Node("row"), ElementStates.Hover, true);
        _screen.Update();

        _screen.Tree.Sizes[_screen.Node("mark")].X.Should().Be(20);
    }

    [Fact]
    public void AChangeTakesTheTimeItsStyleSays()
    {
        TestModel model = new TestModel().With("IsOn", false);
        _screen.WithStyle(".lamp { fill: #000000; width: 100; transition: 0.08s even; &.on { fill: #FFFFFF; width: 200; x: 50; } }")
            .Build("""<Row><Box id="lamp" class="lamp" class.on="{IsOn}"/></Row>""", model);

        model["IsOn"] = true;
        _screen.Update();
        _screen.Look("lamp").Fill.Red.Should().Be(0);
        _screen.Update(0.04f);

        _screen.Look("lamp").Fill.Red.Should().BeInRange(127, 128);
        _screen.Look("lamp").Offset.X.Should().BeApproximately(25, 0.01f);
        _screen.Tree.Sizes[_screen.Node("lamp")].X.Should().BeApproximately(150, 0.01f);

        model["IsOn"] = false;
        _screen.Update();
        _screen.Update(0.04f);
        _screen.Look("lamp").Fill.Red.Should().BeInRange(63, 65, "it turns back from where it is");
        _screen.Update(0.05f);
        _screen.Look("lamp").Fill.Red.Should().Be(0);
        _screen.Screen.Styler.MotionCount.Should().Be(0);
        _screen.Tree.Sizes[_screen.Node("lamp")].X.Should().Be(100);
    }

    [Fact]
    public void ASlowPictureSkipsNoMotion()
    {
        TestModel model = new TestModel().With("Place", 0f);
        _screen.WithStyle(".lamp { x: 0; transition: 0.1s even; }").Build("""<Box class="lamp" id="lamp" x="{Place}"/>""", model);

        model["Place"] = 100f;
        _screen.Update();
        _screen.Update(3);

        _screen.Look("lamp").Offset.X.Should().BeApproximately(50, 0.01f, "one update goes on by a twentieth of a second at most");
    }

    [Fact]
    public void WhatOnlyMovesIsNotPaintedAgain()
    {
        TestModel model = new TestModel().With("Place", 10f);
        _screen.Build("""<Box><Box x="{Place}" fill="#FF0000" size="10" align="left top"/></Box>""", model);
        PaintList list = _screen.Screen.List;
        list.ShapeCount.Should().Be(1);
        list.Groups[1].Place.M31.Should().Be(10);
        ShapeRecord shape = list.Shapes[0];

        model["Place"] = 40f;
        _screen.Update();

        list.Groups[1].Place.M31.Should().Be(40);
        _screen.Tree.IsPaintStale.Should().BeFalse();
        list.Shapes[0].Should().Be(shape);
    }

    [Fact]
    public void AViewThatFollowsAPointIsAsLargeAsItsContentAndMovesAlone()
    {
        _screen.Build("""<Box/>""");
        _screen.With("Sign.slview", """<Row align="center bottom" padding="5"><Box width="30" height="10" fill="#FFFFFF"/></Row>""");
        View sign = _screen.Screen.Show("Sign.slview", null, 5);
        sign.Follow(new Vector2(100, 80), 2, 0.5f);
        _screen.Update();

        PaintList list = _screen.Screen.List;
        Matrix3x2 place = list.Groups[^1].Place;
        Vector2.Transform(Vector2.Zero, place).Should().Be(new Vector2(100 - 40, 80 - 40));
        list.Groups[^1].Opacity.Should().Be(0.5f);

        int version = list.Version;
        sign.Follow(new Vector2(110, 80), 2, 0.5f);
        _screen.Update();
        list.Groups[^1].Place.M31.Should().Be(70);
        list.Version.Should().BeGreaterThan(version);
        version = list.Version;
        _screen.Update();
        list.Version.Should().Be(version, "nothing changed");
    }

    [Fact]
    public void AViewHeldInsideStaysOnTheScreenHoweverFarItsPointIs()
    {
        _screen.Build("""<Box/>""");
        _screen.With("Sign.slview", """<Box align="center bottom" width="30" height="10" fill="#FFFFFF"/>""");
        View sign = _screen.Screen.Show("Sign.slview", null, 5);
        sign.Follow(new Vector2(995, -20), 2, 1);
        _screen.Update();
        Vector2 Place() => Vector2.Transform(Vector2.Zero, _screen.Screen.List.Groups[^1].Place);
        Place().Should().Be(new Vector2(965, -40));

        sign.IsHeldInside = true;
        _screen.Update();

        Place().Should().Be(new Vector2(940, 0));
    }

    [Fact]
    public void AModelIsShownByTheViewMadeForItsKind()
    {
        _screen.With("Sign.slview", """<Text model="Sign" text="{Name}"/>""").Build("""<Box/>""");

        _screen.Screen.Show(new TestModel("Game.Sign").With("Name", "Inn"), 5);
        _screen.Screen.Show(new TestModel("Game.Nobody"), 6);
        _screen.Update();

        _screen.Screen.List.ShapeCount.Should().Be(3, "the inn's sign has three letters");
        _screen.Library.Problems.Messages.Should().ContainSingle().Which.Should().Contain("No view is made for Game.Nobody");
    }

    [Fact]
    public void AllIsSaidAgainWhenTheLanguageChanged()
    {
        TestModel model = new TestModel().With("Name", "Ale");
        _screen.Build("""<Text text="{Name}"/>""", model);
        model.SetSilently("Name", "Bier");
        _screen.Update();
        _screen.Texts().Should().Equal("Ale");

        _screen.Screen.Refresh();
        _screen.Update();

        _screen.Texts().Should().Equal("Bier");
    }

    [Fact]
    public void WhatIsWrongIsToldAndTheRestShows()
    {
        TestModel model = new TestModel("Game.Page").With("Name", "A");

        _screen.Build("<Column>\n  <Text text=\"{Nmae}\"/>\n  <Text text=\"{Name}\"/>\n</Column>", model);
        View broken = _screen.Screen.Show("Missing.slview", null, 1);
        _screen.Update();

        _screen.Texts().Should().Equal("", "A");
        _screen.Library.Problems.Messages.Should().HaveCount(2);
        _screen.Library.Problems.Messages[0].Should().Contain("Page.slview(2,").And.Contain("Game.Page has no 'Nmae'");
        _screen.Library.Problems.Messages[1].Should().Contain("Missing.slview");
        _screen.Screen.Close(broken);
        _screen.Screen.Close(_screen.View);
        _screen.Update();
        _screen.Tree.Count.Should().Be(0);
        _screen.Screen.List.ShapeCount.Should().Be(0);
    }

    [Fact]
    public void AStillScreenAllocatesNothingNorDoesAChangingOne()
    {
        TestModel model = new TestModel().With("Name", "Ale").With("Place", 1f);
        string[] names = ["Ale", "Bread"];
        object[] places = [1f, 2f];
        _screen.WithStyle(".a { transition: 0.1s; } .a:hover { opacity: 0.5; }").Build("""<Column class="a" id="a"><Text text="{Name}"/><Box x="{Place}" size="10" fill="#FFFFFF"/></Column>""", model);
        int node = _screen.Node("a");
        Change();

        Allocations.Least(Change).Should().Be(0);

        void Change()
        {
            for (int i = 0; i < 20; i++)
            {
                model["Name"] = names[i % 2];
                model["Place"] = places[i % 2];
                _screen.Screen.Styler.SetStates(node, ElementStates.Hover, i % 3 == 0);
                _screen.Screen.Update(0.016f);
            }
        }
    }

    private static TestModel Item(string name)
    {
        return new TestModel("Item").With("Name", name);
    }

    private int NodeOf(string words)
    {
        for (int i = 0; i < _screen.Tree.Texts.Rows.Length; i++)
        {
            var row = _screen.Tree.Texts.Rows[i];
            if (row.Letters != null && new string(row.Letters, 0, row.LetterCount) == words)
            {
                return row.Node;
            }
        }

        return -1;
    }

    private int ChildOf(int index)
    {
        int child = _screen.Tree.GetFirst(_screen.Tree.Blocks[_screen.View.Block].Start);
        while (index-- > 0)
        {
            child = _screen.Tree.GetNext(child);
        }

        return child;
    }
}
