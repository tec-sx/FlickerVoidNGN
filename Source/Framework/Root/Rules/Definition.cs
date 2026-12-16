using Straylight.Framework.Texts;

namespace Straylight.Framework.Rules;

/// <summary>A data file that describes a kind of thing (an item, a quest, an interactable). Its identity is a tag. Kits derive their kinds.</summary>
public abstract class Definition
{
    public Tag Id;
    public LocalizedText Name;
    public LocalizedText Description;
    public string? Icon;

    /// <summary>Called once its load's references were found: work out what it derives from its fields and what they name.</summary>
    public virtual void OnLoaded(DefinitionLibrary library)
    {
    }
}
