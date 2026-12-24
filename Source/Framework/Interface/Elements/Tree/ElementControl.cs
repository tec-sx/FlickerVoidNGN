using System.Numerics;
using Straylight.Framework.Elements.Input;

namespace Straylight.Framework.Elements.Tree;

/// <summary>What an element that does more than lie there keeps: a list's items, a slider's value, how far something is scrolled.</summary>
internal abstract class ElementControl
{
    public int Node;

    /// <summary>A press began on it, at a point of the target.</summary>
    public virtual void Press(Vector2 point)
    {
    }

    /// <summary>The pointer moved while the press is held, on it or off it.</summary>
    public virtual void Drag(Vector2 point)
    {
    }

    public virtual void LetGo()
    {
    }

    /// <summary>The wheel turned over it; false when that is nothing to it.</summary>
    public virtual bool Wheel(Vector2 point, float notches)
    {
        return false;
    }

    /// <summary>The keys point somewhere while it has the focus; false to let the focus go there.</summary>
    public virtual bool Step(FocusDirectionType direction)
    {
        return false;
    }
}
