namespace FlickerVoid.EditorLegacy.Core.Timelines;

/// <summary>
/// Something on a lane of a timeline: a span (a clip, a fill) or a point when its length is 0 (a key, a marker). Its kind names
/// the painter that draws it; its source is what the owning editor knows it by.
/// </summary>
public sealed class TimelineItem
{
    public object? Source { get; init; }

    /// <summary>The painter's name: "clip", "fill", "key", "marker" and so on.</summary>
    public string Kind { get; init; } = TimelineKinds.Clip;

    /// <summary>The fewest pixels it is drawn and hit across, so a short one (a shot on the hours of the day) still reads; 0 for none.</summary>
    public double MinWidth { get; init; }

    public double Start { get; set; }

    /// <summary>The length in the scale's unit; 0 makes a point.</summary>
    public double Length { get; set; }

    public double End => Start + Length;

    /// <summary>Where it ends as drawn at a scale: its end, or later so it is at least <see cref="MinWidth"/> pixels across.</summary>
    public double GetDrawnEnd(double pixelsPerUnit)
    {
        if (MinWidth <= 0 || pixelsPerUnit <= 0)
        {
            return End;
        }

        return Math.Max(End, Start + (MinWidth / pixelsPerUnit));
    }

    public bool IsPoint => Length <= 0;

    public string? Label { get; set; }

    /// <summary>The name of an icon drawn before the label, or null.</summary>
    public string? Icon { get; set; }

    public bool IsSelected { get; set; }

    /// <summary>Drawn faded, as a layer that does not play now.</summary>
    public bool IsDimmed { get; set; }

    /// <summary>Waiting for its beat to start: drawn pulsing.</summary>
    public bool IsQueued { get; set; }

    /// <summary>A repeated pass of the clip before it, drawn lighter.</summary>
    public bool IsRepeat { get; set; }

    /// <summary>Whether a triangle at its top right opens a list to pick another in its place, as a clip lists its layer's sounds.</summary>
    public bool HasChoices { get; set; }

    /// <summary>Why it can do nothing as it stands, drawn as a corner in the warning colour with this as its tooltip; empty for none.</summary>
    public string Warning { get; set; } = "";

    /// <summary>Drawn as an outline only, as a marker that will not be sent where it is.</summary>
    public bool IsHollow { get; set; }

    /// <summary>Which of its lane's stacked rows it is drawn in, from 0, as shots playing at once are.</summary>
    public int Row { get; set; }

    /// <summary>How many stacked rows its lane is split into; 1 draws it across the whole lane.</summary>
    public int Rows { get; set; } = 1;

    public bool CanMove { get; init; } = true;

    public bool CanResize { get; init; }

    /// <summary>
    /// The start of the whole it is part of (a loop it repeats in), or null when it is whole: a drag of its end shrinks the whole
    /// back as far as there.
    /// </summary>
    public double? WholeStart { get; set; }

    /// <summary>How much of its look it shows from the look's start, from 0 to 1, as a repeat cut short shows part of its waveform.</summary>
    public double LookShare { get; set; } = 1;

    /// <summary>How much of it has played, from 0 to 1, or NaN when it is not playing.</summary>
    public double Progress { get; set; } = double.NaN;

    /// <summary>What a painter draws inside it (a waveform's peaks), or null.</summary>
    public object? Look { get; set; }
}
