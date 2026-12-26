using System.Numerics;
using Straylight.Framework.Elements.Input;
using Straylight.Framework.Elements.Styles;
using Straylight.Framework.Elements.Tests.Models;
using Straylight.Framework.Elements.Tree;

namespace Straylight.Framework.Elements.Tests.Controls;

/// <summary>A line of text the player writes, the caret in it and what is selected.</summary>
public sealed class FieldControlTests
{
    private const string Name = """
        <Row holds-focus="true" align="left top">
          <Field id="name" size="100 30" value="{Name}" most="12" accept="{Keep}">
            <Box id="fill" part="fill" fill="#FFFFFF"/><Text id="words" part="words"/><Box id="caret" part="caret" width="2" align="left" fill="#FFFFFF"/>
          </Field>
          <Button id="beside" size="50"/>
        </Row>
        """;

    private readonly ViewScreenTestsBuilder _screen = new ViewScreenTestsBuilder();
    private readonly TestModel _model = new TestModel().With("Name", "Ale").With("Keep", new Action(() => { }));

    [Fact]
    public void ItShowsItsValueAndHasACaretOnlyWhileItIsWrittenIn()
    {
        _screen.Build(Name, _model);

        _screen.Text("words").Should().Be("Ale");
        _screen.IsPainted("caret").Should().BeFalse();
        _screen.Screen.IsWriting.Should().BeFalse("it has the focus, and nobody began to write");
        _screen.States("name").Should().HaveFlag(ElementStates.Focus).And.NotHaveFlag(ElementStates.Writing);

        _screen.Screen.Accept().Should().BeTrue();
        _screen.Update();

        _screen.Screen.IsWriting.Should().BeTrue();
        _screen.States("name").Should().HaveFlag(ElementStates.Writing);
        _screen.IsPainted("caret").Should().BeTrue();
    }

    [Fact]
    public void BegunByAKeyAllOfItIsSelectedSoWhatIsTypedReplacesIt()
    {
        Begin();
        _screen.IsPainted("fill").Should().BeTrue();
        _screen.Size("fill").X.Should().Be(Width("Ale"));

        Type("Bé");

        _model["Name"].Should().Be("Bé");
        _screen.Text("words").Should().Be("Bé");
        _screen.IsPainted("fill").Should().BeFalse();
        Caret().Should().Be(Width("Bé"));
    }

    [Fact]
    public void ThePressPutsTheCaretWhereItIsAndADragSelects()
    {
        _screen.Build(Name, _model);

        _screen.Screen.MovePointer(new Vector2(Width("Al") + 1, 15));
        _screen.Screen.PressPointer();
        _screen.Update();
        Caret().Should().Be(Width("Al"));

        _screen.Screen.MovePointer(new Vector2(-50, 15));
        _screen.Screen.ReleasePointer();
        _screen.Update();
        _screen.Screen.GetSelected().Should().Be("Al");

        _screen.Screen.WriteLetter('I');
        _model["Name"].Should().Be("Ie");
    }

    [Fact]
    public void ASecondPressSoonAfterSelectsTheWord()
    {
        _model["Name"] = "Old brown ale";
        _screen.Build(Name, _model);

        Press();
        Press();
        _screen.Screen.GetSelected().Should().Be("brown");

        _screen.Play(1);
        Press();
        _screen.Screen.GetSelected().Should().BeEmpty();

        void Press()
        {
            _screen.Screen.MovePointer(new Vector2(Width("Old br"), 15));
            _screen.Screen.PressPointer();
            _screen.Screen.ReleasePointer();
            _screen.Update();
        }
    }

    [Theory]
    [InlineData(CaretMoveType.Before, "Old al|e")]
    [InlineData(CaretMoveType.WordBefore, "Old |ale")]
    [InlineData(CaretMoveType.Start, "|Old ale")]
    [InlineData(CaretMoveType.After, "Old ale|")]
    public void TheCaretMovesFromTheEnd(CaretMoveType move, string there)
    {
        _model["Name"] = "Old ale";
        Begin();
        _screen.Screen.MoveCaret(CaretMoveType.End, false);

        _screen.Screen.MoveCaret(move, false);
        _screen.Screen.WriteLetter('|');

        _model["Name"].Should().Be(there);
    }

    [Theory]
    [InlineData(CaretMoveType.After, "O|ld ale")]
    [InlineData(CaretMoveType.WordAfter, "Old |ale")]
    [InlineData(CaretMoveType.End, "Old ale|")]
    [InlineData(CaretMoveType.Before, "|Old ale")]
    public void TheCaretMovesFromTheStart(CaretMoveType move, string there)
    {
        _model["Name"] = "Old ale";
        Begin();
        _screen.Screen.MoveCaret(CaretMoveType.Start, false);

        _screen.Screen.MoveCaret(move, false);
        _screen.Screen.WriteLetter('|');

        _model["Name"].Should().Be(there);
    }

    [Fact]
    public void MovedWhileSelectingItSelectsAndMovedWithoutItGoesToThatEdge()
    {
        _model["Name"] = "Old ale";
        Begin();
        _screen.Screen.MoveCaret(CaretMoveType.Start, false);
        _screen.Screen.MoveCaret(CaretMoveType.WordAfter, true);
        _screen.Screen.MoveCaret(CaretMoveType.Before, true);
        _screen.Screen.GetSelected().Should().Be("Old");

        _screen.Screen.MoveCaret(CaretMoveType.After, false);
        _screen.Screen.GetSelected().Should().BeEmpty();
        _screen.Screen.WriteLetter('|');
        _model["Name"].Should().Be("Old| ale");
    }

    [Theory]
    [InlineData(CaretMoveType.Before, "Old b|n ale")]
    [InlineData(CaretMoveType.After, "Old br| ale")]
    [InlineData(CaretMoveType.WordBefore, "Old |n ale")]
    [InlineData(CaretMoveType.WordAfter, "Old br|ale")]
    public void ErasingTakesWhatLiesThatWay(CaretMoveType move, string left)
    {
        _model["Name"] = "Old brn ale";
        Begin();
        _screen.Screen.MoveCaret(CaretMoveType.Start, false);
        for (int i = 0; i < 6; i++)
        {
            _screen.Screen.MoveCaret(CaretMoveType.After, false);
        }

        _screen.Screen.Erase(move);
        _screen.Screen.WriteLetter('|');

        _model["Name"].Should().Be(left);
    }

    [Fact]
    public void ErasingTakesWhatIsSelectedAndNothingMore()
    {
        Begin();
        _screen.Screen.Erase(CaretMoveType.Before);
        _model["Name"].Should().Be("");

        _screen.Screen.Erase(CaretMoveType.Before);
        _screen.Screen.Erase(CaretMoveType.After);
        _model["Name"].Should().Be("");
        _screen.Update();
        Caret().Should().Be(0);
    }

    [Fact]
    public void ALetterOfSeveralSignsIsOne()
    {
        Begin();
        _screen.Screen.WriteText("a");
        _screen.Screen.WriteLetter(0x1F600);
        _screen.Screen.WriteText("e\u0301");

        _screen.Screen.Erase(CaretMoveType.Before);
        _model["Name"].Should().Be("a\U0001F600");
        _screen.Screen.Erase(CaretMoveType.Before);
        _model["Name"].Should().Be("a");
    }

    [Fact]
    public void ItTakesNoMoreLettersThanItsMostAndNeverHalfOfOne()
    {
        Begin();
        Type("0123456789abcdef");
        _model["Name"].Should().Be("0123456789ab");

        _screen.Screen.SelectAll();
        _screen.Screen.WriteText("0123456789a\U0001F600");
        _model["Name"].Should().Be("0123456789a");
    }

    [Fact]
    public void WhatIsPastedIsOneLine()
    {
        Begin();
        _screen.Screen.WriteText("Old\r\nale\t1\n");

        _model["Name"].Should().Be("Old ale 1");
    }

    [Fact]
    public void AcceptEndsItAndRunsWhatItIsFor()
    {
        int kept = 0;
        _model["Keep"] = new Action(() => kept++);
        Begin();
        Type("Bread");

        _screen.Screen.Accept().Should().BeTrue();
        _screen.Update();

        kept.Should().Be(1);
        _screen.Screen.IsWriting.Should().BeFalse();
        _screen.Focused.Should().Be("name");
        _model["Name"].Should().Be("Bread");
        _screen.States("name").Should().NotHaveFlag(ElementStates.Writing);
    }

    [Fact]
    public void GivenUpItHasWhatItHadBefore()
    {
        Begin();
        Type("Bread");

        _screen.Screen.StopWriting(false);
        _screen.Update();

        _model["Name"].Should().Be("Ale");
        _screen.Text("words").Should().Be("Ale");
        _screen.Screen.IsWriting.Should().BeFalse();
    }

    [Fact]
    public void ThePointerPassingOverAnotherLeavesItAloneAndAPressThereEndsIt()
    {
        Begin();
        Type("Bread");
        _screen.Point("beside");
        _screen.Focused.Should().Be("name");
        _screen.Screen.IsWriting.Should().BeTrue();

        _screen.Click("beside");

        _screen.Focused.Should().Be("beside");
        _screen.Screen.IsWriting.Should().BeFalse();
        _model["Name"].Should().Be("Bread");
    }

    [Fact]
    public void APressOnNothingEndsItAndTheFocusStays()
    {
        Begin();

        _screen.Screen.MovePointer(new Vector2(500, 400));
        _screen.Screen.PressPointer();
        _screen.Screen.ReleasePointer();
        _screen.Update();

        _screen.Screen.IsWriting.Should().BeFalse();
        _screen.Focused.Should().Be("name");
    }

    [Fact]
    public void ItEndsAsTheFocusGoesOnAndAsItsViewIsClosedOrHidden()
    {
        Begin();
        _screen.Step(FocusDirectionType.Right).Should().Be("beside");
        _screen.Screen.IsWriting.Should().BeFalse();

        _screen.Step(FocusDirectionType.Left);
        _screen.Screen.Accept();
        _screen.View.IsVisible = false;
        _screen.Update();
        _screen.Screen.IsWriting.Should().BeFalse();

        _screen.View.IsVisible = true;
        _screen.Update();
        _screen.Screen.Accept();
        _screen.Screen.IsWriting.Should().BeTrue();
        _screen.Screen.Close(_screen.View);
        _screen.Screen.IsWriting.Should().BeFalse();
        _screen.Screen.WriteLetter('a');
        _model["Name"].Should().Be("Ale");
    }

    [Fact]
    public void WordsLongerThanItsRoomSlideSoTheCaretIsSeen()
    {
        _model["Name"] = "A very long name";
        _screen.Build(Name.Replace("most=\"12\"", "most=\"40\""), _model);
        float whole = Width("A very long name");
        whole.Should().BeGreaterThan(100);
        Left("words").Should().Be(0);

        _screen.Screen.Accept();
        _screen.Update();
        Left("words").Should().BeApproximately(100 - 2 - whole, 0.01f);
        Left("caret").Should().BeApproximately(98, 0.01f);

        _screen.Screen.MoveCaret(CaretMoveType.Start, false);
        _screen.Update();
        Left("words").Should().Be(0);

        _screen.Screen.MoveCaret(CaretMoveType.End, false);
        _screen.Update();
        _screen.Screen.Accept();
        _screen.Update();
        Left("words").Should().Be(0, "at rest it shows how it begins");
        _screen.Size("name").X.Should().Be(100);
    }

    [Fact]
    public void WordsInItsMiddleHaveTheCaretAtTheirEnd()
    {
        _screen.Build(Name.Replace("part=\"words\"", "part=\"words\" text-align=\"center\""), _model);
        _screen.Screen.Accept();
        _screen.Update();

        Caret().Should().BeApproximately(50 + (Width("Ale") * 0.5f), 0.01f);
        Left("fill").Should().BeApproximately(50 - (Width("Ale") * 0.5f), 0.01f);
    }

    [Fact]
    public void TheCaretBlinksAndIsThereAsItMoves()
    {
        Begin();
        _screen.Play(0.6f);
        _screen.IsPainted("caret").Should().BeFalse();

        _screen.Screen.MoveCaret(CaretMoveType.Before, false);
        _screen.Update();
        _screen.IsPainted("caret").Should().BeTrue();
        _screen.Play(1.1f);
        _screen.IsPainted("caret").Should().BeTrue();
    }

    [Fact]
    public void WhatTheModelMakesOfItIsWhatItShows()
    {
        Begin();
        Type("Bread");
        _model["Name"] = "BR";
        _screen.Update();

        _screen.Text("words").Should().Be("BR");
        _screen.Screen.WriteLetter('a');
        _model["Name"].Should().Be("BRa");
    }

    [Theory]
    [InlineData("""<Field><Box part="track"/></Field>""", "*a Field's part is its words, its caret or its fill*")]
    [InlineData("""<Field><Box part="words"/></Field>""", "*a Field's words are a Text*")]
    [InlineData("""<Field><Box><Text part="words"/></Box></Field>""", "*stands in its Field itself*")]
    [InlineData("""<Slider><Box part="caret"/></Slider>""", "*a Slider's part is its track, fill, thumb, less or more*")]
    public void APartInTheWrongPlaceIsTold(string view, string told)
    {
        _screen.Build(view);

        _screen.Library.Problems.Messages.Should().ContainSingle().Which.Should().Match(told);
    }

    private void Begin()
    {
        _screen.Build(Name, _model);
        _screen.Screen.Accept();
        _screen.Update();
        _screen.Screen.IsWriting.Should().BeTrue();
    }

    private void Type(string letters)
    {
        foreach (char letter in letters)
        {
            _screen.Screen.WriteLetter(letter);
        }

        _screen.Update();
    }

    private float Caret() => Left("caret");

    private float Left(string id)
    {
        int node = _screen.Node(id);
        _screen.Screen.Painter.TryFindBounds(node, out Vector2 least, out Vector2 _).Should().BeTrue();
        return least.X;
    }

    // How wide words are in the field's font.
    private float Width(string words)
    {
        int row = _screen.Tree.Texts.Add(0);
        _screen.Tree.Texts.SetStyle(row, _screen.Tree.Texts.Rows[_screen.Tree.Rows[_screen.Node("words")]].Style);
        _screen.Tree.Texts.SetLetters(row, words);
        float width = _screen.Tree.Texts.Measure(row, 1000).X;
        _screen.Tree.Texts.Remove(row);
        return width;
    }
}
