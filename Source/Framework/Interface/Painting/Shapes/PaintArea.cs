using System;
using System.Numerics;

namespace Straylight.Framework.Painting.Shapes;

/// <summary>Whole pixels of a target, from its top left.</summary>
public readonly struct PaintArea
{
    public static readonly PaintArea None;

    public readonly int X;
    public readonly int Y;
    public readonly int Width;
    public readonly int Height;

    public PaintArea(int x, int y, int width, int height)
    {
        X = x;
        Y = y;
        Width = width;
        Height = height;
    }

    public bool IsNone
    {
        get
        {
            return Width <= 0 || Height <= 0;
        }
    }

    /// <summary>The pixels that what lies between two points touches.</summary>
    public static PaintArea Cover(Vector2 least, Vector2 most)
    {
        int left = (int)MathF.Floor(least.X);
        int top = (int)MathF.Floor(least.Y);
        int right = (int)MathF.Ceiling(most.X);
        int bottom = (int)MathF.Ceiling(most.Y);
        return new PaintArea(left, top, right - left, bottom - top);
    }

    /// <summary>The smallest area that holds both.</summary>
    public static PaintArea Join(in PaintArea first, in PaintArea second)
    {
        if (first.IsNone)
        {
            return second;
        }

        if (second.IsNone)
        {
            return first;
        }

        int left = Math.Min(first.X, second.X);
        int top = Math.Min(first.Y, second.Y);
        int right = Math.Max(first.X + first.Width, second.X + second.Width);
        int bottom = Math.Max(first.Y + first.Height, second.Y + second.Height);
        return new PaintArea(left, top, right - left, bottom - top);
    }

    /// <summary>What of it lies on a target of a size.</summary>
    public PaintArea Cut(int width, int height)
    {
        int left = Math.Clamp(X, 0, width);
        int top = Math.Clamp(Y, 0, height);
        int right = Math.Clamp(X + Width, 0, width);
        int bottom = Math.Clamp(Y + Height, 0, height);
        return new PaintArea(left, top, right - left, bottom - top);
    }
}
