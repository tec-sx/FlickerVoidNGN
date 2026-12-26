using Straylight.Framework.Elements.Models;

namespace Straylight.Framework.Elements.Tree;

/// <summary>A model some elements read, as it was when they last did.</summary>
internal struct ScopeRow
{
    public PlanScope Plan;

    /// <summary>The model; null for a list's text or for none.</summary>
    public ViewModel? Model;

    /// <summary>The text a list has instead of a model.</summary>
    public string? Text;

    public ScopeReader? Reader;

    /// <summary>The model's version the elements show.</summary>
    public int Seen;

    /// <summary>The row it comes from.</summary>
    public int Source;

    /// <summary>Whether the elements have to be told whatever its version, as it is another than before.</summary>
    public bool IsNew;
}
