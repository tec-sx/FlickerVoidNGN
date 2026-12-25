using System;
using System.Collections;
using System.Globalization;
using Noesis;
using Straylight.Framework.Texts;

namespace Straylight.Kits.Interface.Converters;

/// <summary>
/// Shows an element when a value is there: true, a number other than 0, a text that is not empty, a collection with items or any
/// other object; collapses it otherwise. <c>ConverterParameter=Not</c> turns it round.
/// </summary>
public sealed class VisibleConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        bool shown = IsThere(value);
        string? turn = parameter as string;
        if (turn is not null && turn == "Not")
        {
            shown = !shown;
        }

        if (shown)
        {
            return Visibility.Visible;
        }

        return Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }

    private static bool IsThere(object value)
    {
        if (value is null)
        {
            return false;
        }

        if (value is bool)
        {
            return (bool)value;
        }

        if (value is int)
        {
            return (int)value != 0;
        }

        if (value is float)
        {
            return (float)value != 0;
        }

        if (value is LocalizedText)
        {
            return !((LocalizedText)value).IsEmpty;
        }

        string? text = value as string;
        if (text is not null)
        {
            return text.Length > 0;
        }

        ICollection? collection = value as ICollection;
        if (collection is not null)
        {
            return collection.Count > 0;
        }

        return true;
    }
}
