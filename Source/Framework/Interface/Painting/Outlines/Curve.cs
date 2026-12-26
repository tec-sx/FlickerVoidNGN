using System.Numerics;

namespace Straylight.Framework.Painting.Outlines;

/// <summary>
/// A piece of an outline: a quadratic Bézier curve from its start to its end, pulled towards its control. A straight line has its
/// control at its end, which keeps the shader's equation away from a division by zero.
/// </summary>
public readonly struct Curve
{
    public readonly Vector2 Start;
    public readonly Vector2 Control;
    public readonly Vector2 End;

    public Curve(Vector2 start, Vector2 control, Vector2 end)
    {
        Start = start;
        Control = control;
        End = end;
    }

    public static Curve Line(Vector2 start, Vector2 end)
    {
        return new Curve(start, end, end);
    }

    /// <summary>Whether the curve is a straight line as <see cref="Line"/> makes them.</summary>
    public bool IsLine
    {
        get
        {
            return Control == End;
        }
    }

    public Vector2 GetPoint(float time)
    {
        float rest = 1 - time;
        return (Start * (rest * rest)) + (Control * (2 * rest * time)) + (End * (time * time));
    }

    /// <summary>The direction the curve leaves its start in, not of length one; zero for a curve of no length.</summary>
    public Vector2 GetStartDirection()
    {
        Vector2 direction = Control - Start;
        if (direction == Vector2.Zero)
        {
            direction = End - Start;
        }

        return direction;
    }

    /// <summary>The direction the curve arrives at its end in, not of length one; zero for a curve of no length.</summary>
    public Vector2 GetEndDirection()
    {
        Vector2 direction = End - Control;
        if (direction == Vector2.Zero)
        {
            direction = End - Start;
        }

        return direction;
    }

    /// <summary>The curve's two halves at a time, each a curve of its own.</summary>
    public void Split(float time, out Curve first, out Curve second)
    {
        if (IsLine)
        {
            Vector2 between = Vector2.Lerp(Start, End, time);
            first = Line(Start, between);
            second = Line(between, End);
            return;
        }

        Vector2 left = Vector2.Lerp(Start, Control, time);
        Vector2 right = Vector2.Lerp(Control, End, time);
        Vector2 middle = Vector2.Lerp(left, right, time);
        first = new Curve(Start, left, middle);
        second = new Curve(middle, right, End);
    }
}
