using System;
using System.Globalization;
using Noesis;

namespace Straylight.Kits.Interface.Converters;

/// <summary>
/// Turns the name of a picture, such as <c>Stein</c>, into its shape among the theme's icons (<c>Picture.Stein</c>) for a
/// <c>PictureIcon</c> to draw; no shape for an empty name or one the theme does not have.
/// </summary>
public sealed class PictureConverter : IValueConverter
{
    private const string Prefix = "Picture.";

    public object? Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        string? name = value as string;
        if (name is null || name.Length == 0)
        {
            return null;
        }

        ResourceDictionary? resources = GUI.GetApplicationResources();
        string key = Prefix + name;
        if (resources is null || !resources.Contains(key))
        {
            return null;
        }

        return resources[key];
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
