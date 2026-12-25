using System;
using Straylight.Framework.Animation.Timelines;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Acts.Files;

/// <summary>
/// An act as it plays in one circumstance: what has to hold for it, where everybody stands, where hands meet, and its timelines: the
/// one that begins it, the one that goes round while it lasts, and the one that ends it.
/// </summary>
public sealed class ActVersion
{
    /// <summary>How much the ground under the marks may differ in height from the spot's, unless the file says.</summary>
    public const float UsualLevel = 0.25f;

    public string Name = string.Empty;

    /// <summary>What each role has to be or do, asked with it as who acts and the first role as the target.</summary>
    public ConditionSet[] When = Array.Empty<ConditionSet>();

    public ActNeed[] Needs = Array.Empty<ActNeed>();

    public float Level = UsualLevel;

    /// <summary>A mark for each role.</summary>
    public ActMark[] Marks = Array.Empty<ActMark>();

    /// <summary>The radius of the ring the <see cref="Ring"/> stands in, facing in.</summary>
    public float RingRadius;

    /// <summary>The roles laid evenly on a ring, those there, the first behind the spot's middle.</summary>
    public int[] Ring = Array.Empty<int>();

    public ActMeet[] Meets = Array.Empty<ActMeet>();

    public Timeline Enter = null!;

    /// <summary>Goes round until somebody ends the act; null for a short one, which ends by itself.</summary>
    public Timeline? Hold;

    public Timeline? Leave;

    public int FindMeet(string name)
    {
        for (int i = 0; i < Meets.Length; i++)
        {
            if (string.Equals(Meets[i].Name, name, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }
}
