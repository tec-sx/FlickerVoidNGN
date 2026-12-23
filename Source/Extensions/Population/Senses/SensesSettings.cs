using System;
using System.Collections.Generic;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Senses;

/// <summary>
/// A game's numbers for all its people's senses, read from its one <c>.slsenses</c> file by <see cref="SensesFile"/>: what light,
/// movement, wear, fog and rain do to being seen, how sounds carry, what each noise weighs, and the marks others may witness.
/// </summary>
public sealed class SensesSettings
{
    public const string Extension = ".slsenses";

    /// <summary>The tag of areas that sound does not leave but by their portals, the same that Audio's rooms are under.</summary>
    public Tag RoomKind;

    /// <summary>The light at and under which nothing shows, and at and over which all does; 1 is a sunlit day.</summary>
    public float DarkLight = 0.03f;
    public float FullLight = 0.4f;

    /// <summary>How well one standing still shows against one walking, and one running.</summary>
    public float StillSight = 0.6f;
    public float RunSight = 1.3f;

    /// <summary>In metres a second.</summary>
    public float WalkSpeed = 1.4f;
    public float RunSpeed = 2.8f;

    /// <summary>Who hides one among them, how near, and how much each does.</summary>
    public Tag CrowdKind;
    public float CrowdRadius = 2.5f;
    public float CrowdWeight = 0.25f;

    public float FogSight = 1;
    public float RainSight = 0.2f;

    /// <summary>The strength under which nothing is noticed, and from which one can be sure.</summary>
    public float Faint = 0.1f;
    public float Clear = 0.35f;

    /// <summary>The least strength of what stands within a perceiver's near range, however dark.</summary>
    public float NearStrength = 0.5f;

    /// <summary>Seconds between two samples of how a subject shows.</summary>
    public float SampleInterval = 0.25f;

    /// <summary>As many samples as a frame takes; the rest wait their turn, showing as they did before.</summary>
    public int SamplesPerFrame = 100;

    /// <summary>How much longer a sound's way counts round something solid in one room, and through a wall between two.</summary>
    public float Occluded = 2;
    public float ThroughWalls = 3;

    /// <summary>The share of hearing a downpour drowns, and how much of that is left under a roof.</summary>
    public float RainMask = 0.5f;
    public float IndoorRain = 0.4f;

    /// <summary>The speed from which a knock is heard, in metres a second, and how loud one at 8 is.</summary>
    public float ImpactSpeed = 2;
    public float ImpactLoudness = 0.8f;

    public float SmellSeconds = 4;

    public float TellInterval = 0.5f;
    public float TellSeconds = 1.5f;
    public int MostHops = 2;

    /// <summary>How much of the way to sure each kind of noise is worth, heard right at its source.</summary>
    public readonly List<TagNumber> Noises = new List<TagNumber>();

    /// <summary>What others may witness on a subject, and from how far.</summary>
    public readonly List<TagNumber> Marks = new List<TagNumber>();

    public readonly List<TagNumber> Grounds = new List<TagNumber>();
    public readonly List<WearFactor> Wear = new List<WearFactor>();

    /// <summary>The number of the first of the list whose tag this is or is under, else the fallback.</summary>
    internal static float Find(List<TagNumber> list, TagRegistry tags, Tag tag, float fallback)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (tags.IsA(tag, list[i].Tag))
            {
                return list[i].Number;
            }
        }

        return fallback;
    }
}
