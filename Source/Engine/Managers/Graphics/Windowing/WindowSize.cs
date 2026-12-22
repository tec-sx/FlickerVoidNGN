using System;
using System.Globalization;

namespace Straylight.Engine.Managers.Graphics.Windowing;

/// <summary>A window's or a display's size in pixels, written as settings files and the console hold it: 1920x1080.</summary>
public readonly struct WindowSize : IEquatable<WindowSize>
{
    public readonly int Width;
    public readonly int Height;

    public WindowSize(int width, int height)
    {
        Width = width;
        Height = height;
    }

    /// <summary>Reads a size such as 1920x1080 (x, X or ×, spaces around it allowed); false for anything else or a size of 0.</summary>
    public static bool TryParse(ReadOnlySpan<char> text, out WindowSize size)
    {
        size = default;
        int split = text.IndexOfAny('x', 'X', '×');
        if (split < 0)
        {
            return false;
        }

        ReadOnlySpan<char> widthText = text.Slice(0, split).Trim();
        ReadOnlySpan<char> heightText = text.Slice(split + 1).Trim();
        int width;
        bool hasWidth = int.TryParse(widthText, NumberStyles.None, CultureInfo.InvariantCulture, out width);
        int height;
        bool hasHeight = int.TryParse(heightText, NumberStyles.None, CultureInfo.InvariantCulture, out height);
        if (!hasWidth || !hasHeight || width <= 0 || height <= 0)
        {
            return false;
        }

        size = new WindowSize(width, height);
        return true;
    }

    public bool Equals(WindowSize other)
    {
        return Width == other.Width && Height == other.Height;
    }

    public override bool Equals(object? obj)
    {
        if (obj is WindowSize)
        {
            WindowSize other = (WindowSize)obj;
            return Equals(other);
        }

        return false;
    }

    public override int GetHashCode()
    {
        return Width * 65537 + Height;
    }

    public static bool operator ==(WindowSize left, WindowSize right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(WindowSize left, WindowSize right)
    {
        return !left.Equals(right);
    }

    public override string ToString()
    {
        // Two numbers of at most 11 characters each and the x always fit.
        Span<char> buffer = stackalloc char[24];
        int widthLength;
        Width.TryFormat(buffer, out widthLength, default, CultureInfo.InvariantCulture);
        buffer[widthLength] = 'x';
        Span<char> rest = buffer.Slice(widthLength + 1);
        int heightLength;
        Height.TryFormat(rest, out heightLength, default, CultureInfo.InvariantCulture);
        return new string(buffer.Slice(0, widthLength + 1 + heightLength));
    }
}
