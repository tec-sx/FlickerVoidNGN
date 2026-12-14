using Straylight.Framework.Texts;

namespace Straylight.Framework.Rules;

/// <summary>A data file that describes a kind of thing (an item, a quest, an interactable). Its identity is a tag. Kits derive their kinds.</summary>
public abstract class Definition
{
    public Tag Id;
    public LocalizedText Name;
    public LocalizedText Description;
    public string? Icon;
}
