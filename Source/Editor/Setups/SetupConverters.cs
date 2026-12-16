using System.Globalization;

using Avalonia.Data;
using Avalonia.Data.Converters;

using Straylight.Editor.Core.Setups.Files;
using Straylight.Framework.Rules;

namespace Straylight.Editor.Setups;

/// <summary>The setup editor's converters: a value against a choice for segments and tabs, and comparisons as their signs.</summary>
public static class SetupConverters
{
    /// <summary>Whether the value is the parameter, both ways: a checked segment chooses its parameter.</summary>
    public static IValueConverter Is { get; } = new IsConverter();

    public static IReadOnlyList<CompareType> Compares { get; } = Enum.GetValues<CompareType>();

    public static FuncValueConverter<CompareType, string> CompareSymbol { get; } = new(static compare => SetupTypes.ToSymbol(compare));

    /// <summary>A node's share of the graph's cost as the width of the bar along its foot.</summary>
    public static FuncValueConverter<double, double> CostWidth { get; } = new(static share => Math.Round(share * Core.Setups.Graphs.SetupGraphNode.Width));

    private sealed class IsConverter : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            if (value is null || parameter is null)
            {
                return false;
            }

            if (parameter is string text && value is not string)
            {
                string? written = System.Convert.ToString(value, CultureInfo.InvariantCulture);
                return string.Equals(written, text, StringComparison.Ordinal);
            }

            return value.Equals(parameter);
        }

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            if (value is not true)
            {
                return BindingOperations.DoNothing;
            }

            if (targetType == typeof(int) && parameter is string text)
            {
                return int.Parse(text, CultureInfo.InvariantCulture);
            }

            return parameter;
        }
    }
}
