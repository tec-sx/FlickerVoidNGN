namespace Straylight.Framework.Gameplay.Animation.BlendSpaces;

/// <summary>A phase marker a blend space finds in a clip while building: the plant or event it stands for and its time.</summary>
internal readonly struct PhaseMarker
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
