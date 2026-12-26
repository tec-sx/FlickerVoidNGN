using Straylight.Framework.Elements.Markup;

namespace Straylight.Framework.Elements.Tree;

/// <summary>A piece of a value: words, or what a model's property is and what is asked of it.</summary>
internal sealed class PlanPart
{
    /// <summary>The words as they stand, or null.</summary>
    public string? Words;

    /// <summary>The key of a text the player's language gives, or null.</summary>
    public string? Key;

    /// <summary>The scope read, as the block counts them, and the part's place among those that read it.</summary>
    public int Scope;
    public int Index;

    /// <summary>The property, or null for the model or item itself.</summary>
    public string? Property;

    public BindingTestType Test;
    public string? Compared;
    public string? Format;

    /// <summary>Where the file says it; null for words.</summary>
    public MarkupAttribute? Place;
}
