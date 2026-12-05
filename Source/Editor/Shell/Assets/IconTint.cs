using System.Globalization;

using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace FlickerVoid.Editor.Assets;

/// <summary>
/// Tints an icon named as an asset type's (Model, Vehicle, Film) in that type's colour, as the content drawer shows it, so every
/// panel colours the same kinds alike; any other icon keeps the colour its style gives it.
/// </summary>
public sealed class IconTint : IValueConverter
{
    public static IconTint ByName { get; } = new();

    private static readonly Dictionary<string, IBrush> Tints = MakeTints();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is string name && Tints.TryGetValue(name, out IBrush? brush))
        {
            return brush;
        }

        return AvaloniaProperty.UnsetValue;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();

    private static Dictionary<string, IBrush> MakeTints()
    {
        Dictionary<string, IBrush> tints = new(StringComparer.Ordinal);
        foreach (AssetType type in AssetTypes.Files)
        {
            if (type == AssetTypes.Other || tints.ContainsKey(type.Icon))
            {
                continue;
            }

            Color color = Color.Parse(type.Color);
            tints[type.Icon] = new ImmutableSolidColorBrush(color);
        }

        // Lights are the lighting's kind, as moods and environments are.
        IBrush light = tints[AssetTypes.Mood.Icon];
        tints["PointLight"] = light;
        tints["SpotLight"] = light;
        return tints;
    }
}
