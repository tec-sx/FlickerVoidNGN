using System;

namespace Straylight.Framework.Presentation.Audio.Tempo;

/// <summary>
/// Where a clip sounds on a stretch of music, in mixer frames: a region of <see cref="Length"/> frames that starts over when it ends
/// (0 never does), the frames of it the clip sounds on (<see cref="From"/> to <see cref="To"/>), the period its file starts over on
/// within them, how far into its file it is at <see cref="From"/>, and the frame of the region a voice playing it begins at.
/// </summary>
public readonly struct ClipPattern : IEquatable<ClipPattern>
{
    public readonly double Length;
    public readonly double From;
    public readonly double To;
    public readonly double Period;
    public readonly double Offset;
    public readonly double Start;

    public ClipPattern(double length, double from, double to, double period, double offset, double start)
    {
        Length = length;
        From = from;
        To = to;
        Period = period;
        Offset = offset;
        Start = start;
    }

    public bool Equals(ClipPattern other)
    {
        return Length == other.Length && From == other.From && To == other.To && Period == other.Period && Offset == other.Offset && Start == other.Start;
    }

    public override bool Equals(object? obj)
    {
        if (obj is ClipPattern other)
        {
            return Equals(other);
        }

        return false;
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(Length, From, To, Period, Offset, Start);
    }
}
