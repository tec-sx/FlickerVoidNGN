using System.Numerics;
using Straylight.Framework.Elements.Input;
using Straylight.Framework.Elements.Tests.Models;
using Straylight.Framework.Elements.Tree;

namespace Straylight.Framework.Elements.Tests.Controls;

/// <summary>One of several pages shows, slides in beside the one before it and has the focus.</summary>
public sealed class PagesControlTests
{
    private const string Hub = """
        <Box holds-focus="true">
          <Row align="left top"><Button id="tab" size="50" first="true"/></Row>
          <Pages id="pages" class="pages" margin="0 0 0 50" in="{Pages}" shown="{Page}">
            <Row align="left top"><Button size="60"/><Button size="60"/><Text text="{Name}"/></Row>
          </Pages>
        </Box>
        """;

    private readonly ViewScreenTestsBuilder _screen = new ViewScreenTestsBuilder();
    private readonly TestModel _items = new TestModel("Page").With("Name", "items");
    private readonly TestModel _map = new TestModel("Page").With("Name", "map");
    private readonly TestModel _quests = new TestModel("Page").With("Name", "quests");
    private readonly TestModel _model = new TestModel();

    public PagesControlTests()
    {
        _model.With("Pages", new List<TestModel> { _items, _map, _quests }).With("Page", _map);
    }

    [Fact]
    public void APageIsMadeWhenItFirstShowsAndKept()
    {
        _screen.Build(Hub, _model);
        int count = _screen.Tree.Count;
        Shown().Should().Equal("map");

        _model["Page"] = _quests;
        _screen.Update();
        Shown().Should().Equal("quests");
        _screen.Tree.Count.Should().Be(count + 4);

        _model["Page"] = _map;
        _screen.Update();
        Shown().Should().Equal("map");
        _screen.Tree.Count.Should().Be(count + 4, "it was there still");

        _model["Pages"] = new List<TestModel> { _items, _map };
        _screen.Update();
        _screen.Tree.Count.Should().Be(count);
        _model["Page"] = null;
        _screen.Update();
        Shown().Should().BeEmpty();
    }

    [Fact]
    public void TheySlideByTheirOrder()
    {
        _screen.WithStyle(".pages { transition: 0.1s even; }").Build(Hub, _model);
        Lefts().Should().Equal(0);

        _model["Page"] = _quests;
        _screen.Update();
        Lefts().Should().Equal(0, 950);
        _screen.Play(0.04f);
        Lefts().Should().Equal(-380, 570);
        _screen.Screen.IsOverView(new Vector2(60, 10)).Should().BeFalse("the page that goes is no longer pressed");
        _screen.Play(0.08f);
        Lefts().Should().Equal(0);
        Shown().Should().Equal("quests");

        _model["Page"] = _items;
        _screen.Update();
        Lefts().Should().Equal(0, -950);
    }

    [Fact]
    public void ThePageThatComesTakesTheFocusWhereItWasLeft()
    {
        _screen.Build(Hub, _model);
        InPage().Should().Be((_map, 0), "the page before the tabs");
        _screen.Step(FocusDirectionType.Right);
        InPage().Should().Be((_map, 1));

        _model["Page"] = _quests;
        _screen.Update();
        InPage().Should().Be((_quests, 0));
        _model["Page"] = _map;
        _screen.Update();
        InPage().Should().Be((_map, 1));
    }

    [Fact]
    public void PagesInPagesTakeTheFocusToTheInnermost()
    {
        TestModel part = new TestModel("Part"), hub = new TestModel().With("Pages", new List<TestModel> { _model }).With("Page", _model);
        _model.With("Pages", new List<TestModel> { part }).With("Page", part);
        _screen.Build("""
            <Pages holds-focus="true" in="{Pages}" shown="{Page}">
              <Column><Button id="section" size="50"/><Pages in="{Pages}" shown="{Page}"><Button id="content" size="50"/></Pages></Column>
            </Pages>
            """, hub);

        _screen.Tree.Plans[_screen.Screen.Focus.Node].Id.Should().Be("content");
    }

    [Fact]
    public void WithNothingThatHoldsTheFocusNoneIsTaken()
    {
        _screen.Build(Hub.Replace(" holds-focus=\"true\"", ""), _model);

        _screen.Screen.Focus.Node.Should().Be(ElementTree.None);
    }

    private string[] Shown() => _screen.Texts().Where((_, i) => IsTextPainted(i)).ToArray();

    private bool IsTextPainted(int index)
    {
        int node = Tops().Select(top => _screen.Tree.Nexts[_screen.Tree.Nexts[_screen.Tree.Firsts[top]]]).ElementAt(index);
        return _screen.Tree.IsPainted(node);
    }

    // Where the pages painted begin, in the order they were made.
    private float[] Lefts() => Tops().Where(_screen.Tree.IsPainted).Select(top => Left(top)).ToArray();

    private float Left(int top)
    {
        PagesPlace(out Matrix3x2 place, top);
        return MathF.Round(place.M31);
    }

    private void PagesPlace(out Matrix3x2 place, int top)
    {
        var pages = (Straylight.Framework.Elements.Controls.PagesControl)_screen.Tree.GetActing(_screen.Node("pages"));
        place = pages.FindPlace(pages.FindGroup(top));
    }

    private IEnumerable<int> Tops()
    {
        for (int top = _screen.Tree.Firsts[_screen.Node("pages")]; top != ElementTree.None; top = _screen.Tree.Nexts[top])
        {
            yield return top;
        }
    }

    // The page the focus is in and which of its buttons has it.
    private (object? Page, int Button) InPage()
    {
        int node = _screen.Screen.Focus.Node;
        int first = _screen.Tree.Firsts[_screen.Tree.Parents[node]];
        return (_screen.Tree.Blocks[_screen.Tree.BlockOf[node]].Item, node == first ? 0 : 1);
    }
}
