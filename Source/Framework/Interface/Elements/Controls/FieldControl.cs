using System;
using System.Globalization;
using System.Numerics;
using Straylight.Framework.Elements.Input;
using Straylight.Framework.Elements.Models;
using Straylight.Framework.Elements.Styles;
using Straylight.Framework.Elements.Templates;
using Straylight.Framework.Elements.Tree;
using Straylight.Framework.Painting.Shapes;

namespace Straylight.Framework.Elements.Controls;

/// <summary>
/// A line of text the player writes: its words, the caret in them and what is selected. It is written in from a press on it or the key
/// that runs things until that key, a press elsewhere or the focus going on ends it, and gives its model each change.
/// </summary>
internal sealed class FieldControl : ActingControl
{
    // The letters it takes where the file says none.
    private const int PlainMost = 64;

    // How long the caret shows and hides, and how soon a second press is one with the first.
    private const float BlinkSeconds = 0.5f;
    private const float DoublePressSeconds = 0.4f;

    private char[] _letters = new char[16];
    private int _count;
    private int _most = PlainMost;

    // The caret, and the other end of what is selected: the same with nothing selected.
    private int _caret;
    private int _anchor;

    // What it held as the writing began.
    private string _before = string.Empty;
    private bool _isWriting;
    private bool _isDragged;
    private bool _isCaretHidden;
    private float _sinceMove;
    private float _sincePress = float.PositiveInfinity;

    // Its room, how far the words have slid in it, and where the caret stands in them.
    private float _start;
    private float _room;
    private float _slid;
    private float _caretAt;

    public FieldControl(ElementControls controls, int node)
        : base(controls, node)
    {
    }

    public override bool IsCut
    {
        get
        {
            return true;
        }
    }

    // The words end where its padding begins, not at its line.
    public override void FitCut(ref Vector2 position, ref Vector2 size, ref PaintCorners corners)
    {
        position.X += _start;
        size.X = _room;
        corners = default;
    }

    public override void Say(ElementAttributeType attribute, in ViewValue value)
    {
        if (attribute == ElementAttributeType.Most)
        {
            _most = (int)ReadNumber(value);
            return;
        }

        string? text = value.Object as string;
        ReadOnlySpan<char> has = GetLetters();
        if (attribute != ElementAttributeType.Value || has.SequenceEqual(text))
        {
            return;
        }

        SetLetters(text);
        _caret = Math.Min(_caret, _count);
        _anchor = _caret;
    }

    // Its words are on one line however little room there is.
    public override Vector2 Measure(in LayoutStyle style, Vector2 room)
    {
        Vector2 endless = new Vector2(float.PositiveInfinity, room.Y);
        return Controls.Layout.MeasureChildren(Node, style, endless);
    }

    public override void Place(in LayoutStyle style, Vector2 start, Vector2 room)
    {
        _start = start.X;
        _room = room.X;
        int words = FindPart(ElementPartType.Words);
        for (int child = Tree.GetFirst(Node); child != ElementTree.None; child = Tree.GetNext(child))
        {
            Vector2 slot = room;
            if (child == words)
            {
                slot.X = MathF.Max(room.X, Tree.Wanted[child].X);
            }

            Controls.Layout.PlaceInside(child, start, slot, style.ItemsAcross, style.ItemsDown);
        }

        Controls.MarkStale(this);
    }

    public override void Fit()
    {
        int words = FindPart(ElementPartType.Words);
        if (words == ElementTree.None)
        {
            return;
        }

        _caretAt = FindLetterPlace(words, _caret);
        float caretWidth = 0;
        int caret = FindPart(ElementPartType.Caret);
        if (caret != ElementTree.None)
        {
            caretWidth = Tree.Sizes[caret].X;
        }

        // The words slide only as far as the caret needs to be seen, and back as they get shorter.
        float slid = 0;
        if (_isWriting)
        {
            float end = FindLetterPlace(words, _count) + caretWidth;
            float most = MathF.Max(end - _start - _room, 0);
            slid = MathF.Min(_slid, most);
            slid = MathF.Min(slid, _caretAt - _start);
            slid = MathF.Max(slid, _caretAt + caretWidth - _start - _room);
            slid = MathF.Max(slid, 0);
        }

        _slid = slid;
        int fill = FindPart(ElementPartType.Fill);
        if (fill != ElementTree.None && _caret != _anchor)
        {
            float from = FindLetterPlace(words, Math.Min(_caret, _anchor));
            float to = FindLetterPlace(words, Math.Max(_caret, _anchor));
            Controls.Layout.Place(fill, new Vector2(from, Tree.Positions[fill].Y), new Vector2(to - from, Tree.Sizes[fill].Y));
        }

        Tree.IsPlaceStale = true;
    }

    public override int FindGroup(int child)
    {
        if (child == FindPart(ElementPartType.Caret))
        {
            if (_isWriting && !_isCaretHidden)
            {
                return Thumb;
            }

            return NotShown;
        }

        if (child == FindPart(ElementPartType.Fill) && _caret == _anchor)
        {
            return NotShown;
        }

        return Content;
    }

    public override Matrix3x2 FindPlace(int group)
    {
        if (group == Thumb)
        {
            int caret = FindPart(ElementPartType.Caret);
            return Matrix3x2.CreateTranslation(_caretAt - _slid - Tree.Positions[caret].X, 0);
        }

        return Matrix3x2.CreateTranslation(-_slid, 0);
    }

    public override bool Press(Vector2 at)
    {
        int letter = FindLetter(at);
        bool isSecond = _isWriting && letter == _caret && _sincePress < DoublePressSeconds;
        Begin();
        _caret = letter;
        _anchor = letter;
        if (isSecond)
        {
            SelectWord();
        }

        _isDragged = !isSecond;
        _sincePress = 0;
        ShowCaret();
        return true;
    }

    public override void Drag(Vector2 at)
    {
        if (_isDragged)
        {
            _caret = FindLetter(at);
            ShowCaret();
        }
    }

    public override void LetGo()
    {
        _isDragged = false;
    }

    public override bool Advance(float seconds)
    {
        _sincePress += seconds;
        _sinceMove += seconds;
        bool isHidden = ((int)(_sinceMove / BlinkSeconds) & 1) != 0;
        if (isHidden != _isCaretHidden)
        {
            _isCaretHidden = isHidden;
            Tree.IsPaintStale = true;
        }

        return _isWriting;
    }

    /// <summary>Begins to write in it with all of it selected, so what is typed takes its place.</summary>
    public void Enter()
    {
        Begin();
        SelectAll();
    }

    /// <summary>Ends the writing; not kept, it has what it had before.</summary>
    public void Stop(bool isKept)
    {
        _isWriting = false;
        _isDragged = false;
        _anchor = _caret;
        Controls.Styler.SetStates(Node, ElementStates.Writing, false);
        ShowCaret();
        ReadOnlySpan<char> has = GetLetters();
        if (!isKept && !has.SequenceEqual(_before))
        {
            SetLetters(_before);
            _caret = _count;
            _anchor = _caret;
            Tell(_before);
        }
    }

    /// <summary>Puts letters where the caret is, in place of what is selected, as many as there is room for.</summary>
    public void Replace(ReadOnlySpan<char> letters)
    {
        int from = Math.Min(_caret, _anchor);
        int to = Math.Max(_caret, _anchor);
        int room = Math.Max(_most - _count + to - from, 0);
        if (letters.Length > room)
        {
            // Never half of a sign written in two.
            if (room > 0 && char.IsHighSurrogate(letters[room - 1]))
            {
                room--;
            }

            letters = letters.Slice(0, room);
        }

        if (letters.Length == 0 && from == to)
        {
            return;
        }

        ReadOnlySpan<char> has = GetLetters();
        string text = string.Concat(has.Slice(0, from), letters, has.Slice(to));
        SetLetters(text);
        _caret = from + letters.Length;
        _anchor = _caret;
        ShowCaret();
        Tell(text);
    }

    /// <summary>Takes out what is selected, or what lies between the caret and where it would go.</summary>
    public void Erase(CaretMoveType move)
    {
        if (_caret == _anchor)
        {
            _caret = FindMove(move);
        }

        Replace(ReadOnlySpan<char>.Empty);
    }

    public void Move(CaretMoveType move, bool isSelecting)
    {
        bool isStep = move == CaretMoveType.Before || move == CaretMoveType.After;
        if (isStep && !isSelecting && _caret != _anchor)
        {
            // To that edge of what was selected.
            int least = Math.Min(_caret, _anchor);
            int most = Math.Max(_caret, _anchor);
            _caret = most;
            if (move == CaretMoveType.Before)
            {
                _caret = least;
            }
        }
        else
        {
            _caret = FindMove(move);
        }

        if (!isSelecting)
        {
            _anchor = _caret;
        }

        ShowCaret();
    }

    public void SelectAll()
    {
        _anchor = 0;
        _caret = _count;
        ShowCaret();
    }

    public ReadOnlySpan<char> GetSelected()
    {
        int from = Math.Min(_caret, _anchor);
        int to = Math.Max(_caret, _anchor);
        return new ReadOnlySpan<char>(_letters, from, to - from);
    }

    private ReadOnlySpan<char> GetLetters()
    {
        return new ReadOnlySpan<char>(_letters, 0, _count);
    }

    private void Begin()
    {
        if (_isWriting)
        {
            return;
        }

        _isWriting = true;
        _before = new string(_letters, 0, _count);
        Controls.Write(this);
        Controls.Move(this);
        Controls.Styler.SetStates(Node, ElementStates.Writing, true);
    }

    private void SetLetters(ReadOnlySpan<char> letters)
    {
        if (letters.Length > _letters.Length)
        {
            int length = (int)BitOperations.RoundUpToPowerOf2((uint)letters.Length);
            _letters = new char[length];
        }

        letters.CopyTo(_letters);
        _count = letters.Length;
        int words = FindPart(ElementPartType.Words);
        if (words != ElementTree.None && Tree.Texts.SetLetters(Tree.Rows[words], letters))
        {
            Tree.MarkUnmeasured(words);
        }

        Controls.MarkStale(this);
        Tree.IsPaintStale = true;
    }

    private void Tell(string text)
    {
        PlanBinding? binding = Tree.Plans[Node].Value;
        if (IsBound(binding))
        {
            ViewValue value = default;
            value.Set(text);
            Controls.Calls.Write(Node, binding!, value);
        }
    }

    // It is seen from the moment it moves, and so is what is selected.
    private void ShowCaret()
    {
        _sinceMove = 0;
        _isCaretHidden = false;
        Controls.MarkStale(this);
        Tree.IsPaintStale = true;
    }

    private void SelectWord()
    {
        int from = _caret;
        while (from > 0 && !char.IsWhiteSpace(_letters[from - 1]))
        {
            from--;
        }

        int to = _caret;
        while (to < _count && !char.IsWhiteSpace(_letters[to]))
        {
            to++;
        }

        _anchor = from;
        _caret = to;
    }

    private int FindMove(CaretMoveType move)
    {
        int at = _caret;
        switch (move)
        {
            case CaretMoveType.Before:
                return FindBefore(at);
            case CaretMoveType.After:
                if (at < _count)
                {
                    at += StringInfo.GetNextTextElementLength(new ReadOnlySpan<char>(_letters, at, _count - at));
                }

                return at;
            case CaretMoveType.WordBefore:
                while (at > 0 && char.IsWhiteSpace(_letters[at - 1]))
                {
                    at--;
                }

                while (at > 0 && !char.IsWhiteSpace(_letters[at - 1]))
                {
                    at--;
                }

                return at;
            case CaretMoveType.WordAfter:
                while (at < _count && !char.IsWhiteSpace(_letters[at]))
                {
                    at++;
                }

                while (at < _count && char.IsWhiteSpace(_letters[at]))
                {
                    at++;
                }

                return at;
            case CaretMoveType.Start:
                return 0;
            default:
                return _count;
        }
    }

    // A letter may be written in several signs, which only reading from the front tells.
    private int FindBefore(int letter)
    {
        int before = 0;
        int at = 0;
        while (at < letter)
        {
            before = at;
            at += StringInfo.GetNextTextElementLength(new ReadOnlySpan<char>(_letters, at, _count - at));
        }

        return before;
    }

    // Where a letter's left edge stands in the element, before the words slid.
    private float FindLetterPlace(int words, int letter)
    {
        ref PaintSides padding = ref GetStyle(words).Padding;
        Vector2 inside = GetInside(Tree.Sizes[words], padding);
        return Tree.Positions[words].X + padding.Left + Tree.Texts.FindPlace(Tree.Rows[words], letter, inside.X);
    }

    private int FindLetter(Vector2 at)
    {
        int words = FindPart(ElementPartType.Words);
        if (words == ElementTree.None)
        {
            return 0;
        }

        ref PaintSides padding = ref GetStyle(words).Padding;
        Vector2 inside = GetInside(Tree.Sizes[words], padding);
        float across = at.X + _slid - Tree.Positions[words].X - padding.Left;
        return Tree.Texts.FindLetter(Tree.Rows[words], across, inside.X);
    }
}
