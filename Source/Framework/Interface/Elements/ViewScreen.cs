using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;
using Straylight.Framework.Elements.Controls;
using Straylight.Framework.Elements.Input;
using Straylight.Framework.Elements.Models;
using Straylight.Framework.Elements.Styles;
using Straylight.Framework.Elements.Templates;
using Straylight.Framework.Elements.Texts;
using Straylight.Framework.Elements.Tree;
using Straylight.Framework.Painting.Shapes;

namespace Straylight.Framework.Elements;

/// <summary>
/// Views over each other on one target: the player's screen, or a texture on something in the world. Its list is what is to be painted
/// after an update; while nothing changed it is the one from before, and nothing needs to be drawn.
/// </summary>
public sealed class ViewScreen
{
    /// <summary>What to paint.</summary>
    public readonly PaintList List = new PaintList();

    internal readonly ElementTree Tree;
    internal readonly ElementModels Models;
    internal readonly ElementStyler Styler;
    internal readonly ElementBinder Binder;
    internal readonly ElementLayout Layout;
    internal readonly ElementPainter Painter;
    internal readonly ElementControls Controls;
    internal readonly ElementFocus Focus;
    internal readonly ElementPointer Pointer;

    // A picture can show what takes the focus and that what is told of it, so it is drawn again; more than this is a ring.
    private const int MostTurns = 4;

    // The most of a second that what moves goes on in one update.
    private const float LongestStep = 0.05f;

    private readonly ViewLibrary _library;
    private readonly TextTable _texts;
    private readonly ElementCalls _calls;
    private readonly List<View> _views = new List<View>();
    private readonly List<int> _blocks = new List<int>();
    private Vector2 _size = new Vector2(1920, 1080);
    private float _scale = 1;
    private int _fontVersion;
    private int _fileVersion;
    private double _seconds;

    public ViewScreen(ViewLibrary library)
    {
        _library = library;
        _fileVersion = library.Version;
        _texts = new TextTable(library.Fonts);
        Tree = new ElementTree(library.Styles, _texts);
        Models = new ElementModels(Tree, library.Problems);
        Styler = new ElementStyler(Tree, Models, library.Problems);
        Layout = new ElementLayout(Tree);
        Painter = new ElementPainter(Tree, Styler, library, List);
        _calls = new ElementCalls(Tree, Models, library.Problems);
        Controls = new ElementControls(Tree, Styler, Layout, Painter, _calls);
        Binder = new ElementBinder(Tree, Models, Styler, Controls, library);
        Focus = new ElementFocus(Tree, Styler, Painter, Controls, _calls);
        Pointer = new ElementPointer(Tree, Styler, Painter, Focus, _calls);
    }

    /// <summary>The views, lowest first.</summary>
    public IReadOnlyList<View> Views
    {
        get
        {
            return _views;
        }
    }

    /// <summary>Whether any view shows.</summary>
    public bool HasVisibleViews
    {
        get
        {
            for (int i = 0; i < _views.Count; i++)
            {
                if (_views[i].IsVisible)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>The target's size in the views' units.</summary>
    public Vector2 Size
    {
        get
        {
            return _size;
        }
    }

    /// <summary>The target's pixels in one of the views' units.</summary>
    public float Scale
    {
        get
        {
            return _scale;
        }
    }

    /// <summary>Says how large the target is in the views' units, and how many pixels one of them is.</summary>
    public void Resize(Vector2 size, float scale)
    {
        if (size != _size || scale != _scale)
        {
            _size = size;
            _scale = scale;
            Tree.IsPaintStale = true;
        }
    }

    /// <summary>Shows a model by the view made for it, over the views of a lower order and those of its own shown before.</summary>
    public View Show(ViewModel model, int order)
    {
        return Add(null, model, order);
    }

    /// <summary>Shows a view's file with a model, over the views of a lower order and those of its own shown before.</summary>
    public View Show(string path, ViewModel? model, int order)
    {
        return Add(path, model, order);
    }

    /// <summary>Takes a view off the screen.</summary>
    public void Close(View view)
    {
        if (_views.Remove(view))
        {
            Unmake(view);
        }
    }

    /// <summary>Has the views say everything again, as after the language changed.</summary>
    public void Refresh()
    {
        Binder.Refresh(_blocks);
    }

    /// <summary>Brings the views up to date after a time: what the models say, where things lie and what is to be painted.</summary>
    public void Update(float seconds)
    {
        if (_fontVersion != _library.Fonts.Version)
        {
            _fontVersion = _library.Fonts.Version;
            ForgetTexts();
        }

        if (_fileVersion != _library.Version)
        {
            _fileVersion = _library.Version;
            for (int i = 0; i < _views.Count; i++)
            {
                Unmake(_views[i]);
                Make(_views[i]);
            }
        }

        // A picture that took long skips no motion.
        seconds = MathF.Min(seconds, LongestStep);
        Styler.EndNew();
        Styler.Advance(seconds);
        Controls.Advance(seconds);
        Controls.CheckStages();
        _seconds += seconds;
        List.Seconds = (float)_seconds;
        Painter.Advance();

        bool isAgain = true;
        for (int i = 0; i < MostTurns && isAgain; i++)
        {
            Binder.Update(_blocks);
            isAgain = Draw();
        }

        Controls.ShowStages();
    }

    /// <summary>What a view shows, an element a line, for a test or a log to read.</summary>
    public string Describe(View view)
    {
        if (view.Block == ElementTree.None)
        {
            return string.Empty;
        }

        StringBuilder text = new StringBuilder();
        int root = Tree.Blocks[view.Block].Start;
        TreeWriter.Write(Tree, root, 0, text);
        return text.ToString();
    }

    /// <summary>The part of the target where scenes show and glitches and ripples run, drawn again each frame though the list stays the same.</summary>
    public PaintArea Live
    {
        get
        {
            return PaintArea.Join(Controls.Live, Painter.Live);
        }
    }

    /// <summary>Whether the pointer is on a view, so a press is the views' and not the world's behind them.</summary>
    public bool IsPointerOver
    {
        get
        {
            return Pointer.Over != ElementTree.None || Pointer.IsHeld;
        }
    }

    /// <summary>Whether something pressed holds the pointer until it is let go, wherever it goes, such as a slider's thumb.</summary>
    public bool IsPointerHeld
    {
        get
        {
            return Pointer.IsHeld;
        }
    }

    /// <summary>Whether a view stops the pointer at a point of the target.</summary>
    public bool IsOverView(Vector2 point)
    {
        return Painter.FindHit(point) != ElementTree.None;
    }

    /// <summary>The pointer is at a point of the target now, in its pixels.</summary>
    public void MovePointer(Vector2 point)
    {
        Pointer.Move(point);
    }

    /// <summary>The pointer is on this target no longer.</summary>
    public void LeavePointer()
    {
        Pointer.Leave();
    }

    public void PressPointer()
    {
        Pointer.Press();
    }

    /// <summary>Lets go of what the pointer pressed, which runs it when the pointer is still on it.</summary>
    public void ReleasePointer()
    {
        Pointer.Release();
    }

    /// <summary>Turns the wheel over what the pointer is on, away from the player for more; false when nothing there takes it.</summary>
    public bool TurnWheel(float notches)
    {
        return Pointer.Wheel(notches);
    }

    /// <summary>Points somewhere with the keys: what is in focus takes it, as a slider does, or the focus goes there.</summary>
    public bool Step(FocusDirectionType direction)
    {
        int node = Focus.Node;
        if (node != ElementTree.None && Tree.Plans[node].IsActing)
        {
            ActingControl control = Tree.GetActing(node);
            if (control.Step(direction))
            {
                return true;
            }
        }

        return Focus.Move(direction);
    }

    /// <summary>
    /// Runs what is in focus, as the key for it does; false when nothing is or it does nothing. A field is begun to be written in with all
    /// of it selected, and one that is written in is ended and run.
    /// </summary>
    public bool Accept()
    {
        int node = Focus.Node;
        if (node == ElementTree.None || !Focus.CanTake(node))
        {
            return false;
        }

        if (Tree.Plans[node].Type == ElementType.Field && !IsWriting)
        {
            FieldControl field = (FieldControl)Tree.GetActing(node);
            field.Enter();
            return true;
        }

        Controls.StopWriting(true);
        PlanBinding? run = Tree.Plans[node].Accept ?? Tree.Plans[node].Press;
        if (run == null)
        {
            return false;
        }

        Painter.Ripples.StartAround(node);
        _calls.Run(node, run);
        return true;
    }

    /// <summary>Whether the player writes in a field, so the keys are its and no action's.</summary>
    public bool IsWriting
    {
        get
        {
            return Controls.Written != null;
        }
    }

    /// <summary>Writes a letter, by its Unicode number, in place of what is selected.</summary>
    public void WriteLetter(int letter)
    {
        if (!Rune.IsValid(letter) || Controls.Written == null)
        {
            return;
        }

        Rune rune = new Rune(letter);
        Span<char> signs = stackalloc char[2];
        int count = rune.EncodeToUtf16(signs);
        Controls.Written.Replace(signs.Slice(0, count));
    }

    /// <summary>Writes a text, as one pasted, in place of what is selected: on one line, whatever it was on.</summary>
    public void WriteText(string text)
    {
        if (Controls.Written == null)
        {
            return;
        }

        StringBuilder line = new StringBuilder(text.Length);
        for (int i = 0; i < text.Length; i++)
        {
            if (!char.IsControl(text[i]))
            {
                line.Append(text[i]);
            }
            else if (text[i] != '\r' && i < text.Length - 1)
            {
                line.Append(' ');
            }
        }

        Controls.Written.Replace(line.ToString());
    }

    /// <summary>Moves the caret of the field written in, selecting what it passes or nothing.</summary>
    public void MoveCaret(CaretMoveType move, bool isSelecting)
    {
        if (Controls.Written != null)
        {
            Controls.Written.Move(move, isSelecting);
        }
    }

    /// <summary>Erases what is selected in the field written in, or up to where its caret would go.</summary>
    public void Erase(CaretMoveType move)
    {
        if (Controls.Written != null)
        {
            Controls.Written.Erase(move);
        }
    }

    public void SelectAll()
    {
        if (Controls.Written != null)
        {
            Controls.Written.SelectAll();
        }
    }

    /// <summary>Whether something is selected in the field written in.</summary>
    public bool HasSelected
    {
        get
        {
            return Controls.Written != null && Controls.Written.GetSelected().Length > 0;
        }
    }

    /// <summary>What is selected in the field written in; empty for nothing.</summary>
    public string GetSelected()
    {
        if (Controls.Written == null)
        {
            return string.Empty;
        }

        return Controls.Written.GetSelected().ToString();
    }

    /// <summary>Ends the writing in a field if there is any; not kept, the field has what it had before.</summary>
    public void StopWriting(bool isKept)
    {
        Controls.StopWriting(isKept);
    }

    // Lays out and paints what changed; true when that changed what is to be seen once more.
    private bool Draw()
    {
        bool isMoved = false;
        for (int i = 0; i < _views.Count; i++)
        {
            View view = _views[i];
            isMoved |= view.IsMoved;
            if (view.IsShownOtherwise)
            {
                view.IsShownOtherwise = false;
                Tree.IsPaintStale = true;
            }

            if (view.IsVisible && view.Block != ElementTree.None)
            {
                PlaceView(view);
            }
        }

        Controls.Fit();
        isMoved |= Tree.IsPlaceStale;
        bool isPainted = Tree.IsPaintStale;
        if (isPainted)
        {
            Paint();
        }
        else if (isMoved)
        {
            Move();
        }

        Tree.IsLayoutStale = false;
        Tree.IsPaintStale = false;
        Tree.IsPlaceStale = false;
        if (isPainted)
        {
            Focus.Settle();
        }

        if (isPainted || isMoved)
        {
            Pointer.Refresh();
        }

        return Tree.IsLayoutStale || Tree.IsPaintStale || Tree.IsPlaceStale || Binder.IsStale;
    }

    /// <summary>The first element of a view with an id, or none.</summary>
    internal int Find(View view, string id)
    {
        if (view.Block == ElementTree.None)
        {
            return ElementTree.None;
        }

        int root = Tree.Blocks[view.Block].Start;
        int node = root;
        while (node != ElementTree.None)
        {
            if (Tree.Plans[node].Id == id)
            {
                return node;
            }

            node = Tree.GetNextInside(node, root);
        }

        return ElementTree.None;
    }

    private View Add(string? path, ViewModel? model, int order)
    {
        View view = new View(path, model, order);
        int place = _views.Count;
        while (place > 0 && _views[place - 1].Order > order)
        {
            place--;
        }

        _views.Insert(place, view);
        Make(view);
        return view;
    }

    private void Make(View view)
    {
        string? path = view.Path;
        if (path == null)
        {
            path = _library.FindViewFor(view.Model!.ModelType);
        }

        view.Plan = null;
        if (path != null)
        {
            view.Plan = _library.FindPlan(path);
        }

        if (view.Plan == null)
        {
            return;
        }

        view.Block = Binder.Add(view.Plan, view.Model);
        _blocks.Add(view.Block);
        view.IsShownOtherwise = true;
    }

    private void Unmake(View view)
    {
        if (view.Block != ElementTree.None)
        {
            _blocks.Remove(view.Block);
            Binder.Remove(view.Block);
            view.Block = ElementTree.None;
        }

        Tree.IsPaintStale = true;
    }

    private void PlaceView(View view)
    {
        int root = Tree.Blocks[view.Block].Start;
        if (view.FollowsPoint)
        {
            Layout.UpdateFree(root);
        }
        else
        {
            Layout.Update(root, _size);
        }
    }

    private void Paint()
    {
        Painter.Begin();
        for (int i = 0; i < _views.Count; i++)
        {
            View view = _views[i];
            view.Row = ElementTree.None;
            view.IsMoved = false;
            if (view.IsVisible && view.Block != ElementTree.None)
            {
                int root = Tree.Blocks[view.Block].Start;
                Matrix3x2 place = FindPlace(view, root);
                view.Row = Painter.Paint(root, place, view.Opacity);
            }
        }
    }

    private void Move()
    {
        for (int i = 0; i < _views.Count; i++)
        {
            View view = _views[i];
            if (view.IsMoved && view.Row != ElementTree.None)
            {
                Matrix3x2 place = FindPlace(view, Tree.Blocks[view.Block].Start);
                Painter.SetPlace(view.Row, place, view.Opacity);
            }

            view.IsMoved = false;
        }

        Painter.Move();
    }

    private Matrix3x2 FindPlace(View view, int root)
    {
        ref LayoutStyle layout = ref Tree.Styles.Layouts[Tree.StyleOf[root]];
        Vector2 anchor = new Vector2(FindAnchor(layout.AlignAcross), FindAnchor(layout.AlignDown));
        return view.FindPlace(Tree.Sizes[root], anchor, _size) * Matrix3x2.CreateScale(_scale);
    }

    private static float FindAnchor(StyleAlignType align)
    {
        if (align == StyleAlignType.Start)
        {
            return 0;
        }

        if (align == StyleAlignType.End)
        {
            return 1;
        }

        return 0.5f;
    }

    private void ForgetTexts()
    {
        _texts.Forget();
        for (int i = 0; i < _texts.Rows.Length; i++)
        {
            if (_texts.IsUsed(i))
            {
                Tree.MarkUnmeasured(_texts.Rows[i].Node);
            }
        }
    }
}
