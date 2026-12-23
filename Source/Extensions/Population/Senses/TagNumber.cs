using Straylight.Framework.Rules;

namespace Straylight.Extensions.Senses;

/// <summary>A tag of the settings and its number: a noise's weight, a mark's range in metres, how loud steps are on a ground.</summary>
public readonly struct TagNumber
{
    public readonly Tag Tag;
    public readonly float Number;

    public TagNumber(Tag tag, float number)
    {
        Tag = tag;
        Number = number;
    }
}
