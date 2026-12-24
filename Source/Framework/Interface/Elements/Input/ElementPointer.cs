using System.Numerics;
using Straylight.Framework.Elements.Styles;
using Straylight.Framework.Elements.Tree;

namespace Straylight.Framework.Elements.Input;

/// <summary>
/// The pointer over a screen: what it is on, what it presses and what it drags. Moving it onto something that takes the focus gives it
/// the focus, so one lit look serves the pointer and the keys.
/// </summary>
internal sealed class ElementPointer
{
    private readonly ElementTree _tree;
    private readonly ElementStyler _styler;
    private readonly ElementPainter _painter;
    private readonly ElementFocus _focus;
    private readonly ElementCalls _calls;
    private readonly StateChain _over;
    private ElementHandle _pressed = ElementHandle.None;
    private Vector2 _point = new Vector2(float.NaN);

    public ElementPointer(ElementTree tree, ElementStyler styler, ElementPainter painter, ElementFocus focus, ElementCalls calls)
    {
        _tree = tree;
        _styler = styler;
        _painter = painter;
        _focus = focus;
        _calls = calls;
        _over = new StateChain(tree, styler, ElementStates.Hover);
    }

    /// <summary>The innermost element the pointer is on, or none.</summary>
    public int Over
    {
        get
        {
            return _over.Innermost;
        }
    }

    /// <summary>Whether a press is held that began on a view.</summary>
    public bool IsHeld
    {
        get
        {
            return _pressed.Node != ElementTree.None;
        }
    }

    public void Move(Vector2 point)
    {
        if (point == _point)
        {
            return;
        }

        _point = point;
        int over = _painter.FindHit(point);
        _over.Set(over);
        int pressed = _tree.Find(_pressed);
        if (pressed != ElementTree.None)
        {
            ElementControl? control = FindControl(pressed);
            if (control != null)
            {
                control.Drag(point);
            }

            return;
        }

        FocusOver(over);
    }

    /// <summary>Takes the pointer off the screen, letting go of what it held.</summary>
    public void Leave()
    {
        _point = new Vector2(float.NaN);
        _over.Set(ElementTree.None);
        LetGo();
    }

    /// <summary>Looks what lies under the pointer now that the views were painted again; the focus stays, as nobody moved it.</summary>
    public void Refresh()
    {
        if (float.IsNaN(_point.X))
        {
            return;
        }

        int over = _painter.FindHit(_point);
        _over.Set(over);
    }

    public void Press()
    {
        LetGo();
        int over = _painter.FindHit(_point);
        FocusOver(over);
        int target = FindTarget(over);
        if (target == ElementTree.None)
        {
            return;
        }

        _pressed = _tree.GetHandle(target);
        _styler.SetStates(target, ElementStates.Pressed, true);
        ElementControl? control = FindControl(target);
        if (control != null)
        {
            control.Press(_point);
        }
    }

    /// <summary>Lets go, which runs what the press began on if the pointer is still on it.</summary>
    public void Release()
    {
        int pressed = _tree.Find(_pressed);
        LetGo();
        if (pressed == ElementTree.None || !_focus.CanTake(pressed))
        {
            return;
        }

        int over = _painter.FindHit(_point);
        PlanBinding? press = _tree.Plans[pressed].Press;
        if (press != null && over != ElementTree.None && _tree.IsInside(over, pressed))
        {
            _calls.Run(pressed, press);
        }
    }

    /// <summary>Hands the wheel's notches to the innermost control under the pointer that takes them; false when none does.</summary>
    public bool Wheel(float notches)
    {
        int node = _painter.FindHit(_point);
        while (node != ElementTree.None)
        {
            ElementControl? control = FindControl(node);
            if (control != null && control.Wheel(_point, notches))
            {
                return true;
            }

            node = _tree.Parents[node];
        }

        return false;
    }

    private void FocusOver(int over)
    {
        int target = FindTarget(over);
        if (target != ElementTree.None)
        {
            _focus.Set(target);
        }
        else if (_focus.Holder == ElementTree.None)
        {
            // With no part that keeps it, the focus is no more than what the pointer is on.
            _focus.Set(ElementTree.None);
        }
    }

    // The innermost element around a point that can be acted on.
    private int FindTarget(int node)
    {
        while (node != ElementTree.None && !_focus.CanTake(node))
        {
            node = _tree.Parents[node];
        }

        return node;
    }

    private void LetGo()
    {
        int pressed = _tree.Find(_pressed);
        _pressed = ElementHandle.None;
        if (pressed == ElementTree.None)
        {
            return;
        }

        _styler.SetStates(pressed, ElementStates.Pressed, false);
        ElementControl? control = FindControl(pressed);
        if (control != null)
        {
            control.LetGo();
        }
    }

    private ElementControl? FindControl(int node)
    {
        if (!_tree.Plans[node].IsActing)
        {
            return null;
        }

        return _tree.Controls[_tree.Rows[node]];
    }
}
