using System.Numerics;
using System.Runtime.InteropServices;

namespace FlickerVoid.Engine.Ui.Drawing;

/// <summary>A rectangle of the interface: its top left corner and its size, with y running down.</summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct UiRect(float X, float Y, float Width, float Height)
{
    public float Right => X + Width;

    public float Bottom => Y + Height;

    public Vector2 Position => new(X, Y);

    public Vector2 Size => new(Width, Height);

    /// <summary>The smallest rectangle holding every point.</summary>
    public static UiRect Around(ReadOnlySpan<Vector2> points)
    {
        Vector2 low = points[0];
        Vector2 high = points[0];
        foreach (Vector2 point in points)
        {
            low = Vector2.Min(low, point);
            high = Vector2.Max(high, point);
        }

        return new UiRect(low.X, low.Y, high.X - low.X, high.Y - low.Y);
    }

    /// <summary>The rectangle grown by an amount on every side.</summary>
    public UiRect Inflate(float amount) => new(X - amount, Y - amount, Width + (amount * 2), Height + (amount * 2));
}
