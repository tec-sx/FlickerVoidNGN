using System.Globalization;

using Avalonia.Controls;
using Avalonia.Media;

namespace FlickerVoid.EditorLegacy.Controls.Mix;

/// <summary>Draws and reads the decibel scales the meters, gain bars and faders share.</summary>
public static class DecibelScale
{
    public const double Floor = -60;

    /// <summary>The fader's marks, loudest first, and where each sits up it.</summary>
    private static readonly double[] FaderMarks = [6, 0, -6, -12, -24, -48];

    private static readonly double[] FaderPlaces = [1, 0.79, 0.58, 0.37, 0.04, 0];

    public static double ToPosition(double decibels, double lowest, double highest)
    {
        double clamped = Math.Clamp(decibels, lowest, highest);
        return (clamped - lowest) / (highest - lowest);
    }

    /// <summary>Where a level sits up a fader or an upright meter, 0 at the foot to 1 at +6 dB, spaced as the designs space their marks.</summary>
    public static double ToFader(double decibels)
    {
        double clamped = Math.Clamp(decibels, FaderMarks[^1], FaderMarks[0]);
        for (int index = 1; index < FaderMarks.Length; index++)
        {
            if (clamped >= FaderMarks[index])
            {
                double share = (clamped - FaderMarks[index]) / (FaderMarks[index - 1] - FaderMarks[index]);
                return FaderPlaces[index] + (share * (FaderPlaces[index - 1] - FaderPlaces[index]));
            }
        }

        return 0;
    }

    /// <summary>The decibels at a place up a fader, 0 to 1.</summary>
    public static double FromFader(double place)
    {
        double clamped = Math.Clamp(place, 0, 1);
        for (int index = 1; index < FaderPlaces.Length; index++)
        {
            if (clamped >= FaderPlaces[index])
            {
                double share = (clamped - FaderPlaces[index]) / (FaderPlaces[index - 1] - FaderPlaces[index]);
                return FaderMarks[index] + (share * (FaderMarks[index - 1] - FaderMarks[index]));
            }
        }

        return FaderMarks[^1];
    }

    public static double FromLevel(double level)
    {
        if (level <= 0.0001)
        {
            return Floor;
        }

        return 20 * Math.Log10(level);
    }

    public static IBrush Brush(Control control, string key, IBrush fallback)
    {
        if (control.TryFindResource(key, control.ActualThemeVariant, out object? value) && value is IBrush brush)
        {
            return brush;
        }

        return fallback;
    }

    public static FormattedText Text(string text, double size, IBrush brush)
    {
        return new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Typeface.Default, size, brush);
    }

    /// <summary>A scale mark as written beside a fader: "+6", "0", "-12".</summary>
    public static string Mark(double decibels)
    {
        string number = decibels.ToString("0", CultureInfo.InvariantCulture);
        if (decibels > 0)
        {
            return "+" + number;
        }

        return number;
    }
}
