using System.Diagnostics.CodeAnalysis;
using System.Globalization;

using Silk.NET.Maths;

namespace FlickerVoid.EngineLegacy.Platform.Windowing;

/// <summary>A window's or a display's size in pixels, written as settings files and the console hold it: 1920x1080.</summary>
public readonly record struct WindowSize(int Width, int Height) : IParsable<WindowSize>
{
    public static WindowSize Parse(string s, IFormatProvider? provider)
    {
        if (!TryParse(s, provider, out WindowSize size))
        {
            throw new FormatException($"'{s}' is not a size such as 1920x1080.");
        }

        return size;
    }

    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out WindowSize result)
    {
        result = default;
        if (s is null)
        {
            return false;
        }

        string[] parts = s.Split(['x', 'X', '×'], StringSplitOptions.TrimEntries);
        if (parts.Length != 2)
        {
            return false;
        }

        bool hasWidth = int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int width);
        bool hasHeight = int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int height);
        if (!hasWidth || !hasHeight || width <= 0 || height <= 0)
        {
            return false;
        }

        result = new WindowSize(width, height);
        return true;
    }

    public static WindowSize From(Vector2D<int> size) => new(size.X, size.Y);

    public Vector2D<int> ToVector() => new(Width, Height);

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Width}x{Height}");
}
