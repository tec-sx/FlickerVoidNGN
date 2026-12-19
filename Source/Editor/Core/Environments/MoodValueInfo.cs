using System;
using System.Collections.Generic;

using Straylight.Framework.Presentation.Direction.Moods;

namespace Straylight.Editor.Core.Environments;

/// <summary>A value of the world's light an environment can draw, as the Day dock lists it: its name, its heading and whether it is a colour.</summary>
public sealed class MoodValueInfo
{
    private static readonly List<MoodValueInfo> Drawable = MakeAll();

    private MoodValueInfo(int value, string group)
    {
        Value = value;
        Name = MoodValues.GetName(value);
        Group = group;
        IsColor = MoodValues.GetKind(value) == MoodValueKindType.Color;
        Offset = MoodValues.GetOffset(value);
    }

    /// <summary>Every value an environment can draw, in the mood's order.</summary>
    public static IReadOnlyList<MoodValueInfo> All
    {
        get { return Drawable; }
    }

    /// <summary>The value's number in the Framework's mood.</summary>
    public int Value { get; }

    /// <summary>The value's name as files spell it, such as <c>fogColor</c>.</summary>
    public string Name { get; }

    /// <summary>The heading it is edited under: Sun, Sky, Fog, Weather or Grade.</summary>
    public string Group { get; }

    public bool IsColor { get; }

    /// <summary>Where its first number lies in a mood sample.</summary>
    public int Offset { get; }

    public static MoodValueInfo? Find(string name)
    {
        for (int index = 0; index < Drawable.Count; index++)
        {
            if (string.Equals(Drawable[index].Name, name, StringComparison.Ordinal))
            {
                return Drawable[index];
            }
        }

        return null;
    }

    private static List<MoodValueInfo> MakeAll()
    {
        List<MoodValueInfo> all = new List<MoodValueInfo>();
        for (int value = 0; value < MoodValues.Count; value++)
        {
            if (MoodValues.GetOwner(value) != MoodOwnerType.World)
            {
                continue;
            }

            MoodValueKindType kind = MoodValues.GetKind(value);
            if (kind != MoodValueKindType.Number && kind != MoodValueKindType.Color)
            {
                continue;
            }

            string name = MoodValues.GetName(value);
            string group = GetGroup(name);
            all.Add(new MoodValueInfo(value, group));
        }

        return all;
    }

    // The headings the old editor gave the values; any value it did not know is graded.
    private static string GetGroup(string name)
    {
        if (name == "rain" || name == "dust")
        {
            return "Weather";
        }

        if (name == "ambient" || name == "ambientOcclusion" || name == "ambientOcclusionRadius" || name == "reflectionIntensity")
        {
            return "Sky";
        }

        if (name == "exposure" || name == "contrast" || name == "power" || name == "saturation" || name == "tint")
        {
            return "Grade";
        }

        if (name.StartsWith("sun", StringComparison.Ordinal) && !name.StartsWith("sunDisc", StringComparison.Ordinal) && !name.StartsWith("sunGlow", StringComparison.Ordinal))
        {
            return "Sun";
        }

        if (name.StartsWith("moon", StringComparison.Ordinal) && !name.StartsWith("moonDisc", StringComparison.Ordinal) && name != "moonCorona")
        {
            return "Sun";
        }

        if (name.StartsWith("shadow", StringComparison.Ordinal) || name == "contactShadowLength")
        {
            return "Sun";
        }

        if (name.StartsWith("fog", StringComparison.Ordinal) || name.StartsWith("haze", StringComparison.Ordinal) || name.StartsWith("beam", StringComparison.Ordinal))
        {
            return "Fog";
        }

        if (name.StartsWith("sky", StringComparison.Ordinal) || name.StartsWith("star", StringComparison.Ordinal) || name.StartsWith("sunDisc", StringComparison.Ordinal)
            || name.StartsWith("sunGlow", StringComparison.Ordinal) || name.StartsWith("moonDisc", StringComparison.Ordinal) || name == "moonCorona" || name == "horizonSoftness")
        {
            return "Sky";
        }

        return "Grade";
    }
}
