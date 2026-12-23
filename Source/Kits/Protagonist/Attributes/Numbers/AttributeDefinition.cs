using System;
using System.Text.Json.Serialization;
using Straylight.Framework.Rules;

namespace Straylight.Kits.Attributes.Numbers;

/// <summary>
/// A number every sheet has (<c>"type": "attribute"</c>), named by its id everywhere: a skill, a resource, a standing. Its range, whose
/// most may be another attribute's value (<c>mostFrom</c>), what a new sheet starts with and how it is made whole. With terms
/// (<c>from</c>) it is worked out, <c>offset + times * value</c> of each, and nothing sets or changes it.
/// </summary>
public sealed class AttributeDefinition : Definition
{
    /// <summary>The furthest a number goes either way.</summary>
    public const float MostNumber = 1_000_000;

    /// <summary>What group of the interface shows it.</summary>
    public Tag Category;

    [EditRange(-MostNumber, MostNumber)]
    public float Least;

    [EditRange(-MostNumber, MostNumber)]
    public float Most = 100;

    public DefinitionRef<AttributeDefinition> MostFrom = new DefinitionRef<AttributeDefinition>();

    [EditRange(-MostNumber, MostNumber)]
    public float Start;

    public RoundingType Rounding;

    /// <summary>A rise is shown as a loss, as of drink in the blood.</summary>
    public bool LessIsBetter;

    [EditRange(-MostNumber, MostNumber)]
    public float Offset;

    public AttributeTerm[] From = Array.Empty<AttributeTerm>();

    /// <summary>Its place in every sheet, after those it is worked out from; given as the game starts.</summary>
    internal int Slot = Unplaced;

    internal const int Unplaced = -1;

    /// <summary>Whether it is worked out from others.</summary>
    [JsonIgnore]
    public bool IsDerived
    {
        get
        {
            return From.Length > 0;
        }
    }

    public override void OnLoaded(DefinitionLibrary library)
    {
        Ranges.Cut(library, this, "least", ref Least, -MostNumber, MostNumber);
        Ranges.Cut(library, this, "most", ref Most, -MostNumber, MostNumber);
        Ranges.Cut(library, this, "offset", ref Offset, -MostNumber, MostNumber);
        if (Most < Least)
        {
            library.Tell(this, "its most is less than its least, so it is taken as the least.");
            Most = Least;
        }

        float most = Most;
        if (MostFrom.Value is not null)
        {
            most = MostNumber;
        }

        Ranges.Cut(library, this, "start", ref Start, Least, most);
        for (int i = 0; i < From.Length; i++)
        {
            Ranges.Cut(library, this, "times", ref From[i].Times, -1000, 1000);
        }
    }
}
