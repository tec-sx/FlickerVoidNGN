using System;
using System.Globalization;
using Straylight.Framework.Texts;

namespace Straylight.Framework.Interface.UI.Controls;

/// <summary>
/// Turns a <see cref="LocalizedText"/> a view binds into the chosen language, or, for a fixed label, the text declared in code under
/// the key given (<c>Text="{Binding Converter={StaticResource Words}, ConverterParameter=Interface.Menu.Yes}"</c>), so a view model
/// keeps no words of its own. The views read their bindings again as the language changes.
/// </summary>
public sealed class WordsConverter : Noesis.IValueConverter
{
    /// <summary>The texts of the interface that runs; one runs at a time, as NoesisGUI's resources are the process's.</summary>
    internal static TextManager? Texts;

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (Texts is null)
        {
            return string.Empty;
        }

        string? key = parameter as string;
        if (key is not null)
        {
            return Texts.Get(key);
        }

        if (value is LocalizedText)
        {
            LocalizedText text = (LocalizedText)value;
            return Texts.Get(in text);
        }

        return string.Empty;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotSupportedException("Words are only read.");
    }
}
