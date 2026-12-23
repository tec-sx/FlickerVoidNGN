using Straylight.Framework.Texts;

namespace Straylight.Kits.Attributes;

/// <summary>Every word the kit says of its own, in breakdowns and refusals.</summary>
public static class AttributeTexts
{
    public static readonly LocalizedText Base = new LocalizedText("Attribute.Base", "Base", "What a number is before anything changes it.");
    public static readonly LocalizedText Most = new LocalizedText("Attribute.Most", "At most", "The line of a breakdown where a number is cut to its most.");
    public static readonly LocalizedText Least = new LocalizedText("Attribute.Least", "At least", "The line of a breakdown where a number is raised to its least.");
    public static readonly LocalizedText Rounded = new LocalizedText("Attribute.Rounded", "Rounded", "The line of a breakdown where a number is made whole.");
    public static readonly LocalizedText Roll = new LocalizedText("Check.Roll", "Roll", "The dice of a check, among what adds to it.");
    public static readonly LocalizedText Difficulty = new LocalizedText("Check.Difficulty", "Difficulty", "What a check must reach.");
    public static readonly LocalizedText Taken = new LocalizedText("Modifier.Taken", "Already taken", "Why a perk can't be chosen: it is.");
}
