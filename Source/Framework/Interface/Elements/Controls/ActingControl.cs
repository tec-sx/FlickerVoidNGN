using System;
using System.Globalization;
using System.Numerics;
using Straylight.Framework.Elements.Input;
using Straylight.Framework.Elements.Models;
using Straylight.Framework.Elements.Templates;
using Straylight.Framework.Elements.Tree;
using Straylight.Framework.Painting.Shapes;

namespace Straylight.Framework.Elements.Controls;

/// <summary>
/// A control that the pointer and the keys act on and that places what lies in it by a value of its own. Points are told in the units of
/// its element, from its upper left corner.
/// </summary>
internal abstract class ActingControl : ElementControl
{
    /// <summary>What a child of it is painted as: not at all, where the layout put it, or at a place the control says.</summary>
    public const int NotShown = -1;
    public const int InPlace = 0;
    public const int Content = 1;
    public const int Leaving = 2;
    public const int Thumb = 3;

    /// <summary>Whether it waits to be fitted again, and whether it is on its way somewhere.</summary>
    public bool IsStale;
    public bool IsMoving;

    protected readonly ElementControls Controls;
    protected readonly ElementTree Tree;

    protected ActingControl(ElementControls controls, int node)
    {
        Controls = controls;
        Tree = controls.Tree;
        Node = node;
    }

    /// <summary>Whether what lies in it is cut off at its edges now.</summary>
    public virtual bool IsCut
    {
        get
        {
            return false;
        }
    }

    /// <summary>The part of its box that what lies in it is cut off to: all of it unless a control says less.</summary>
    public virtual void FitCut(ref Vector2 position, ref Vector2 size, ref PaintCorners corners)
    {
    }

    /// <summary>A value an attribute of its tag gives it.</summary>
    public virtual void Say(ElementAttributeType attribute, in ViewValue value)
    {
    }

    /// <summary>What its content wants of a room, its own margin and padding aside.</summary>
    public virtual Vector2 Measure(in LayoutStyle style, Vector2 room)
    {
        return Controls.Layout.MeasureChildren(Node, style, room);
    }

    /// <summary>Gives its content its places in a room.</summary>
    public virtual void Place(in LayoutStyle style, Vector2 start, Vector2 room)
    {
        Controls.Layout.PlaceChildren(Node, style, start, room);
    }

    /// <summary>After it was laid out or its value changed: sizes what its value sizes.</summary>
    public virtual void Fit()
    {
    }

    /// <summary>Goes on where it is going; false once it is there.</summary>
    public virtual bool Advance(float seconds)
    {
        return false;
    }

    /// <summary>What a child is painted as.</summary>
    public virtual int FindGroup(int child)
    {
        return InPlace;
    }

    /// <summary>Where a group of its children has gone from where the layout put them.</summary>
    public virtual Matrix3x2 FindPlace(int group)
    {
        return Matrix3x2.Identity;
    }

    /// <summary>A press at a point; false when that is nothing to it, so what lies around it is asked.</summary>
    public virtual bool Press(Vector2 at)
    {
        return false;
    }

    /// <summary>The pointer moved while the press is held, on it or off it.</summary>
    public virtual void Drag(Vector2 at)
    {
    }

    public virtual void LetGo()
    {
    }

    /// <summary>The wheel turned over it, away from the player for more; false when that is nothing to it.</summary>
    public virtual bool Wheel(Vector2 at, float notches)
    {
        return false;
    }

    /// <summary>The keys point somewhere while it has the focus; false to let the focus go there.</summary>
    public virtual bool Step(FocusDirectionType direction)
    {
        return false;
    }

    /// <summary>Has an element in it be seen.</summary>
    public virtual void Reveal(int node, bool isAtOnce)
    {
    }

    /// <summary>Its element is taken away.</summary>
    public virtual void End()
    {
    }

    protected ref LayoutStyle GetStyle(int node)
    {
        return ref Tree.Styles.Layouts[Tree.StyleOf[node]];
    }

    protected ref LookStyle GetLook()
    {
        return ref Tree.Styles.Looks[Tree.StyleOf[Node]];
    }

    /// <summary>The element that is a part of it, or none.</summary>
    protected int FindPart(ElementPartType part)
    {
        int local = Tree.Plans[Node].Parts[(int)part];
        if (local == PlanNode.None)
        {
            return ElementTree.None;
        }

        return Tree.Blocks[Tree.BlockOf[Node]].Start + local;
    }

    /// <summary>Where an element that lies in it was put, seen from its own corner.</summary>
    protected Vector2 FindPosition(int node)
    {
        Vector2 position = Vector2.Zero;
        while (node != Node)
        {
            position += Tree.Positions[node];
            node = Tree.Parents[node];
        }

        return position;
    }

    protected bool IsOn(int part, Vector2 at)
    {
        if (part == ElementTree.None)
        {
            return false;
        }

        Vector2 inside = at - FindPosition(part);
        Vector2 size = Tree.Sizes[part];
        return inside.X >= 0 && inside.Y >= 0 && inside.X < size.X && inside.Y < size.Y;
    }

    protected static double ReadNumber(in ViewValue value)
    {
        double number = value.Number;
        if (value.Type == ViewValueType.Text)
        {
            double.TryParse((string?)value.Object, NumberStyles.Float, CultureInfo.InvariantCulture, out number);
        }

        return number;
    }

    /// <summary>The room in an element's padding.</summary>
    protected static Vector2 GetInside(Vector2 size, in PaintSides padding)
    {
        Vector2 inside = size - new Vector2(padding.Left + padding.Right, padding.Top + padding.Bottom);
        return Vector2.Max(inside, Vector2.Zero);
    }

    /// <summary>Whether a value comes from the model, which is then told of another and says it back.</summary>
    protected static bool IsBound(PlanBinding? binding)
    {
        return binding != null && binding.Parts[0].Property != null;
    }
}
