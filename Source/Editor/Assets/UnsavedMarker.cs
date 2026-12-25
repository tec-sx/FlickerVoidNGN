using System.Globalization;

using Avalonia.Data.Converters;

namespace Straylight.Editor.Assets;

/// <summary>Matches tabs and recycled tiles to the pending files, including settings stored beside their source.</summary>
public sealed class UnsavedMarker : IMultiValueConverter
{
    public static UnsavedMarker Instance { get; } = new UnsavedMarker();

    public object Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        string? path = values[0] as string;
        IReadOnlyList<string>? files = values[1] as IReadOnlyList<string>;
        if (path is null || files is null)
        {
            return false;
        }

        string key = path.Replace('\\', '/');
        foreach (string file in files)
        {
            string candidate = file.Replace('\\', '/');
            if (AssetTypes.IsSettings(candidate))
            {
                candidate = Path.ChangeExtension(candidate, null);
            }

            if (ContentManager.PathComparer.Equals(key, candidate))
            {
                return true;
            }
        }

        return false;
    }
}
