using System.Globalization;

namespace FlickerVoid.EngineLegacy.Animation.Graphs;

/// <summary>Writes the numbers of node reports the same way everywhere: invariant, two decimals for weights, whole degrees.</summary>
internal static class ReportText
{
    public static string Amount(float value) => value.ToString("0.00", CultureInfo.InvariantCulture);

    public static string Seconds(float value) => value.ToString("0.00", CultureInfo.InvariantCulture) + " s";

    public static string Degrees(float radians) => float.RadiansToDegrees(radians).ToString("0", CultureInfo.InvariantCulture) + "\u00B0";

    public static string Number(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}
