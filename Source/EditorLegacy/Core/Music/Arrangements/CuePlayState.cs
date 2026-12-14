namespace FlickerVoid.EditorLegacy.Core.Music.Arrangements;

/// <summary>What the preview plays: the cue heard, the cue a change waits to enter and the bars before it leaves, NaN when none.</summary>
public readonly record struct CuePlayState(string? Live, string? Queued, double BarsToChange)
{
    public static CuePlayState Stopped { get; } = new(null, null, double.NaN);

    /// <summary>"next bar", "in 3 bars", or empty when the bars aren't known yet.</summary>
    public string DescribeWait()
    {
        if (double.IsNaN(BarsToChange))
        {
            return string.Empty;
        }

        int bars = Math.Max(1, (int)Math.Ceiling(BarsToChange - 1e-6));
        if (bars == 1)
        {
            return "next bar";
        }

        return $"in {bars} bars";
    }
}
