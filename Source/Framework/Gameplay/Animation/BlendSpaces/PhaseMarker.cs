namespace Straylight.Framework.Gameplay.Animation.BlendSpaces;

/// <summary>A phase marker found in a clip as a blend space is built: the plant, beat or event it stands for, and its time in the clip.</summary>
public readonly struct PhaseMarker
{
    public readonly string Name;

    public readonly float Time;

    public PhaseMarker(string name, float time)
    {
        Name = name;
        Time = time;
    }

    /// <summary>Orders markers by time, then by name.</summary>
    public static int Compare(PhaseMarker first, PhaseMarker second)
    {
        if (first.Time != second.Time)
        {
            return first.Time.CompareTo(second.Time);
        }

        return string.CompareOrdinal(first.Name, second.Name);
    }
}
