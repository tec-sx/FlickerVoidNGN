using System.Collections.Generic;
using System.Numerics;
using Straylight.Framework.Elements.Models;
using Straylight.Framework.Elements.Styles;
using Straylight.Framework.Elements.Templates;
using Straylight.Framework.Elements.Tree;

namespace Straylight.Framework.Elements.Inspection;

/// <summary>
/// Finds the element that shows at a point of a screen's views and tells what makes it look as it does. It keeps to the element as the
/// views' files are saved, and can hold it in a state, as if the pointer were on it.
/// </summary>
public sealed class ViewInspector
{
    private readonly ViewScreen _screen;
    private readonly ReportWriter _writer;

    // The way to the element from its view's first: the place among those of the same around it.
    private readonly List<int> _way = new List<int>();
    private View? _view;
    private ElementHandle _element = ElementHandle.None;
    private ElementStates _held;
    private int _painting;
    private int _changes;

    public ViewInspector(ViewScreen screen)
    {
        _screen = screen;
        _writer = new ReportWriter(screen.Tree, screen.Styler, screen.Models);
    }

    /// <summary>What there is to tell of the element, or null with none chosen or none there now.</summary>
    public ElementReport? Report { get; private set; }

    /// <summary>The states the element is held in whatever the pointer and the keys do.</summary>
    public ElementStates Held
    {
        get
        {
            return _held;
        }

        set
        {
            int node = _screen.Tree.Find(_element);
            if (node != ElementTree.None)
            {
                _screen.Styler.SetStates(node, _held & ~value, false);
            }

            _held = value;
        }
    }

    /// <summary>Chooses the element in front at a point of the target that shows something there, or else the innermost one; false for none.</summary>
    public bool Choose(Vector2 point)
    {
        int found = ElementTree.None;
        int seen = ElementTree.None;
        View? foundIn = null;
        View? seenIn = null;
        IReadOnlyList<View> views = _screen.Views;
        for (int i = 0; i < views.Count; i++)
        {
            if (!views[i].IsVisible || views[i].Block == ElementTree.None)
            {
                continue;
            }

            int root = _screen.Tree.Blocks[views[i].Block].Start;
            for (int node = root; node != ElementTree.None; node = _screen.Tree.GetNextInside(node, root))
            {
                if (_screen.Tree.Plans[node].Type == ElementType.Each || !_screen.Painter.IsAt(node, point))
                {
                    continue;
                }

                found = node;
                foundIn = views[i];
                if (IsSeen(node))
                {
                    seen = node;
                    seenIn = views[i];
                }
            }
        }

        if (seen != ElementTree.None)
        {
            Choose(seen, seenIn);
        }
        else
        {
            Choose(found, foundIn);
        }

        return Report != null;
    }

    /// <summary>Chooses one of the elements around, by its place in the report.</summary>
    public void GoOut(int around)
    {
        int node = _screen.Tree.Find(_element);
        for (int i = 0; i <= around && node != ElementTree.None; i++)
        {
            node = _screen.Tree.Parents[node];
        }

        if (node != ElementTree.None)
        {
            Choose(node, _view);
        }
    }

    public void Clear()
    {
        Choose(ElementTree.None, null);
    }

    /// <summary>Holds the element in its states and tells it anew where it may have changed, after the screen was brought up to date.</summary>
    public void Update()
    {
        if (_view == null)
        {
            return;
        }

        int node = _screen.Tree.Find(_element);
        if (node == ElementTree.None)
        {
            // Its view was made again, as after a file was saved.
            node = Follow();
            _element = ElementHandle.None;
            Report = null;
            if (node == ElementTree.None)
            {
                return;
            }

            _element = _screen.Tree.GetHandle(node);
        }

        if (_held != ElementStates.None)
        {
            _screen.Styler.SetStates(node, _held, true);
        }

        if (Report == null || _painting != _screen.Tree.Paintings || _changes != ViewModel.Changes || Report.States != _screen.Tree.States[node])
        {
            Tell(node);
        }
    }

    /// <summary>The box round the element on the target; false when it is not in the picture.</summary>
    public bool TryGetBounds(out Vector2 least, out Vector2 most)
    {
        int node = _screen.Tree.Find(_element);
        if (node == ElementTree.None)
        {
            least = Vector2.Zero;
            most = Vector2.Zero;
            return false;
        }

        return _screen.Painter.TryFindBounds(node, out least, out most);
    }

    private void Choose(int node, View? view)
    {
        if (node != ElementTree.None && node == _screen.Tree.Find(_element))
        {
            return;
        }

        Held = ElementStates.None;
        _view = view;
        _way.Clear();
        if (node == ElementTree.None)
        {
            _element = ElementHandle.None;
            Report = null;
            return;
        }

        _element = _screen.Tree.GetHandle(node);
        for (int at = node; _screen.Tree.Parents[at] != ElementTree.None; at = _screen.Tree.Parents[at])
        {
            int place = FindPlace(at);
            _way.Insert(0, place);
        }

        Tell(node);
    }

    private void Tell(int node)
    {
        Report = _writer.Write(node);
        _painting = _screen.Tree.Paintings;
        _changes = ViewModel.Changes;
    }

    private int FindPlace(int node)
    {
        int place = 0;
        int before = _screen.Tree.Firsts[_screen.Tree.Parents[node]];
        while (before != node)
        {
            before = _screen.Tree.Nexts[before];
            place++;
        }

        return place;
    }

    // As far as the way still leads.
    private int Follow()
    {
        if (_view!.Block == ElementTree.None)
        {
            return ElementTree.None;
        }

        int node = _screen.Tree.Blocks[_view.Block].Start;
        for (int i = 0; i < _way.Count; i++)
        {
            int inside = _screen.Tree.Firsts[node];
            for (int place = 0; place < _way[i] && inside != ElementTree.None; place++)
            {
                inside = _screen.Tree.Nexts[inside];
            }

            if (inside == ElementTree.None)
            {
                return node;
            }

            node = inside;
        }

        return node;
    }

    // Whether there is anything to be seen of an element itself.
    private bool IsSeen(int node)
    {
        switch (_screen.Tree.Plans[node].Type)
        {
            case ElementType.Text:
            case ElementType.Icon:
            case ElementType.Shape:
            case ElementType.Picture:
            case ElementType.Stage:
                return true;
        }

        ref LookStyle look = ref _screen.Tree.Styles.Looks[_screen.Tree.StyleOf[node]];
        return look.FillData != null || look.Fill.Alpha > 0 || (look.Line.Alpha > 0 && !look.LineWidths.IsZero);
    }
}
