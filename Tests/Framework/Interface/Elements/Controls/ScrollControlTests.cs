using System.Numerics;
using Straylight.Framework.Elements.Input;
using Straylight.Framework.Elements.Tests.Models;

namespace Straylight.Framework.Elements.Tests.Controls;

/// <summary>What is higher than its room shows a part of itself, and is brought where it is asked for.</summary>
public sealed class ScrollControlTests
{
    // Ten buttons of 50 in a room of 200, beside a bar of 10 with a margin of 5.
    private const string List = """
        <Box holds-focus="true">
          <Scroll id="scroll" class="list" size="200 200" align="left top">
            <Column id="content"><Each in="{Items}"><Button height="50"/></Each></Column>
            <Box id="bar" part="bar" width="10" margin="0 0 0 5" fill="#000000"><Box id="thumb" part="thumb" min-height="20" fill="#FFFFFF"/></Box>
          </Scroll>
        </Box>
        """;

    private readonly ViewScreenTestsBuilder _screen = new ViewScreenTestsBuilder();
    private readonly TestModel _model = new TestModel();

    public ScrollControlTests()
    {
        Fill(10);
    }

    [Fact]
    public void ItsBarIsThereWhileNotAllFitsAndTakesRoom()
    {
        _screen.Build(List, _model);
        Width("content").Should().Be(185);
        _screen.Bounds("bar").Should().Be((new Vector2(190, 0), new Vector2(200, 200)));
        _screen.Bounds("thumb").Should().Be((new Vector2(190, 0), new Vector2(200, 80)));

        Fill(4);
        _screen.Update();

        Width("content").Should().Be(200);
        _screen.IsPainted("bar").Should().BeFalse();
        _screen.Screen.MovePointer(new Vector2(20, 20));
        _screen.Screen.TurnWheel(-1).Should().BeFalse("all of it shows");
    }

    [Fact]
    public void TheWheelMovesItAsFarAsItGoes()
    {
        _screen.Build(List, _model);
        _screen.Screen.MovePointer(new Vector2(20, 20));

        _screen.Screen.TurnWheel(-1).Should().BeTrue();
        _screen.Update();
        Top(0).Should().Be(-120);
        _screen.Bounds("thumb").Least.Y.Should().BeApproximately(48, 0.01f);
        _screen.Screen.TurnWheel(-9).Should().BeTrue();
        _screen.Update();
        Top(0).Should().Be(-300);
        _screen.Screen.TurnWheel(-1).Should().BeFalse("what lies around it may take it");
        _screen.Screen.TurnWheel(20).Should().BeTrue();
        _screen.Update();
        Top(0).Should().Be(0);
    }

    [Fact]
    public void ItGoesThereInTheTimeItsStyleSaysWithoutBeingPaintedAgain()
    {
        _screen.WithStyle(".list { transition: 0.1s; }").Build(List, _model);
        _screen.Screen.MovePointer(new Vector2(20, 20));
        int paintings = _screen.Tree.Paintings;

        _screen.Screen.TurnWheel(-1);
        _screen.Play(0.02f);
        Top(0).Should().BeInRange(-119, -10);
        _screen.Play(0.1f);

        Top(0).Should().Be(-120);
        _screen.Tree.Paintings.Should().Be(paintings);
    }

    [Fact]
    public void TheKeysBringWhatTheyGoToIntoSight()
    {
        _screen.Build(List, _model);
        for (int i = 0; i < 3; i++)
        {
            _screen.Step(FocusDirectionType.Down);
        }

        Top(0).Should().Be(-25, "an eighth of the room stays free below, so what comes next shows");
        for (int i = 0; i < 9; i++)
        {
            _screen.Step(FocusDirectionType.Down);
        }

        Top(0).Should().Be(-300);
        _screen.Step(FocusDirectionType.Up);
        Top(0).Should().Be(-300, "it shows already");
    }

    [Fact]
    public void ThePointerOnWhatIsCutOffScrollsNothing()
    {
        _screen.Build(List, _model);

        _screen.Screen.MovePointer(new Vector2(20, 190));
        _screen.Update();

        Top(0).Should().Be(0);
        _screen.Screen.MovePointer(new Vector2(20, 210));
        _screen.Screen.IsPointerOver.Should().BeFalse("what is cut off isn't there");
    }

    [Fact]
    public void ItsThumbIsDraggedAndAPressBesideItBringsItThere()
    {
        _screen.Build(List, _model);

        _screen.Drag(new Vector2(195, 10), new Vector2(195, 70));
        Top(0).Should().BeApproximately(-150, 0.01f);
        _screen.Drag(new Vector2(195, 190), new Vector2(195, 191));
        Top(0).Should().BeApproximately(-300, 0.01f);
    }

    [Fact]
    public void WhatIsLeftOfItIsShownAsItGetsShorter()
    {
        _screen.Build(List, _model);
        _screen.Screen.MovePointer(new Vector2(20, 20));
        _screen.Screen.TurnWheel(-9);

        Fill(5);
        _screen.Update();

        Top(0).Should().Be(-50);
    }

    [Fact]
    public void ScrollingAllocatesNothing()
    {
        _screen.WithStyle(".list { transition: 0.1s; }").Build(List, _model);
        _screen.Screen.MovePointer(new Vector2(20, 20));
        Act();

        long before = GC.GetAllocatedBytesForCurrentThread();
        Act();

        (GC.GetAllocatedBytesForCurrentThread() - before).Should().Be(0);

        void Act()
        {
            for (int i = 0; i < 40; i++)
            {
                _screen.Screen.TurnWheel(i % 8 < 4 ? -1 : 1);
                _screen.Screen.Step((FocusDirectionType)(i % 4));
                _screen.Screen.Update(0.016f);
            }
        }
    }

    private void Fill(int count)
    {
        _model["Items"] = Enumerable.Range(0, count).Select(i => i.ToString()).ToList();
    }

    private float Width(string id) => _screen.Tree.Sizes[_screen.Node(id)].X;

    // Where the button of an item was painted.
    private float Top(int index)
    {
        int node = _screen.Tree.GetFirst(_screen.Node("content"));
        for (int i = 0; i < index; i++)
        {
            node = _screen.Tree.GetNext(node);
        }

        for (int i = 0; i < _screen.Screen.Painter.HitCount; i++)
        {
            if (_screen.Screen.Painter.Hits[i].Element.Node == node)
            {
                _screen.Screen.Painter.GetBounds(_screen.Screen.Painter.Hits[i], out Vector2 least, out _);
                return least.Y;
            }
        }

        throw new InvalidOperationException("It wasn't painted.");
    }
}
