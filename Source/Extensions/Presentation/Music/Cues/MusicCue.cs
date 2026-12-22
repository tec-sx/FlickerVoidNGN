using Straylight.Framework.Rules;

namespace Straylight.Extensions.Presentation.Music.Cues;

/// <summary>
/// A named region of an arrangement's bars that loops until another cue is asked for, as a part of a song: the street, the inn.
/// Its name is the tag that asks for it (or any tag below it). A change leaves it on its next <see cref="Leave"/> line and enters
/// the next cue at its start or at the same place.
/// </summary>
public sealed class MusicCue
{
    public Tag Name;

    /// <summary>The bar it starts on, counted from 1.</summary>
    public double Bar;
    public double Bars;
    public MusicCueLeaveType Leave;
    public MusicCueEnterType Enter;

    public MusicCue(Tag name, double bar, double bars)
    {
        Name = name;
        Bar = bar;
        Bars = bars;
        Leave = MusicCueLeaveType.Bar;
        Enter = MusicCueEnterType.Start;
    }
}
