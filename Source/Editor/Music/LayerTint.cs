using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace Straylight.Editor.Music;

/// <summary>
/// The theme's colours of the music editor by key: a layer's (<c>EditorTrack1</c> to <c>6</c>, by its place in the arrangement,
/// which its lane, its header and its mixer strip share) and a cue's (<c>EditorCue1</c> to <c>8</c>).
/// </summary>
public static class LayerTint
{
    private const int Count = 6;

    public static FuncValueConverter<int, IBrush?> Brush { get; } = new(index => new ImmutableSolidColorBrush(Find(index)));

    /// <summary>A theme colour by its key, as a colour.</summary>
    public static FuncValueConverter<string?, Color> ColorByKey { get; } = new(FindKey);

    /// <summary>A theme colour by its key, as a brush.</summary>
    public static FuncValueConverter<string?, IBrush?> BrushByKey { get; } = new(key => new ImmutableSolidColorBrush(FindKey(key)));

    public static Color Find(int index)
    {
        string key = $"EditorTrack{(Math.Abs(index) % Count) + 1}";
        return FindKey(key);
    }

    /// <summary>A theme colour by its key; grey for none, and off the editor's own thread, as in a test without a window.</summary>
    public static Color FindKey(string? key)
    {
        if (key is not null && Application.Current is { } app && app.CheckAccess() && app.TryGetResource(key, app.ActualThemeVariant, out object? found) && found is Color color)
        {
            return color;
        }

        return Colors.Gray;
    }
}
