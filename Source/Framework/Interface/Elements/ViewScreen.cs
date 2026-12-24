using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Framework.Elements.Models;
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
    internal readonly ElementStyler Styler;
    internal readonly ElementBinder Binder;
    internal readonly ElementLayout Layout;
    internal readonly ElementPainter Painter;

    private readonly ViewLibrary _library;
    private readonly TextTable _texts;
    private readonly List<View> _views = new List<View>();
    private readonly List<int> _blocks = new List<int>();
    private Vector2 _size = new Vector2(1920, 1080);
    private float _scale = 1;
    private int _fontVersion;

    public ViewScreen(ViewLibrary library)
    {
        _library = library;
        _texts = new TextTable(library.Fonts);
        Tree = new ElementTree(library.Styles, _texts);
        ElementModels models = new ElementModels(Tree, library.Problems);
        Styler = new ElementStyler(Tree, models, library.Problems);
        Binder = new ElementBinder(Tree, models, Styler, library);
        Layout = new ElementLayout(Tree);
        Painter = new ElementPainter(Tree, library, List);
    }

    /// <summary>The views, lowest first.</summary>
    public IReadOnlyList<View> Views
    {
        get
        {
            return _views;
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

    /// <summary>Shows a view's file with a model, over the views of a lower order and those of its own shown before.</summary>
    public View Show(string path, ViewModel? model, int order)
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

    /// <summary>Takes a view off the screen.</summary>
    public void Close(View view)
    {
        if (!_views.Remove(view))
        {
            return;
        }

        if (view.Block != ElementTree.None)
        {
            _blocks.Remove(view.Block);
            Binder.Remove(view.Block);
            view.Block = ElementTree.None;
        }

        Tree.IsPaintStale = true;
    }

    /// <summary>Brings the views up to date after a time: what the models say, where things lie and what is to be painted.</summary>
    public void Update(float seconds)
    {
        if (_fontVersion != _library.Fonts.Version)
        {
            _fontVersion = _library.Fonts.Version;
            ForgetTexts();
        }

        Binder.Update(_blocks);
        if (Styler.MotionCount > 0)
        {
            Styler.Advance(seconds);
        }

        bool isMoved = Tree.IsPlaceStale;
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

        if (Tree.IsPaintStale)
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

    private void Make(View view)
    {
        view.Plan = _library.FindPlan(view.Path);
        if (view.Plan == null)
        {
            return;
        }

        view.Block = Binder.Add(view.Plan, view.Model);
        _blocks.Add(view.Block);
        view.IsShownOtherwise = true;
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
        return view.FindPlace(Tree.Sizes[root]) * Matrix3x2.CreateScale(_scale);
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
