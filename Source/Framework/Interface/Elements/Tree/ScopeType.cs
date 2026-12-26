namespace Straylight.Framework.Elements.Tree;

/// <summary>Where a scope's model comes from.</summary>
internal enum ScopeType : byte
{
    /// <summary>It is given with the block: the view's model, a list's item.</summary>
    Given,

    /// <summary>It is one of a block around.</summary>
    Outer,

    /// <summary>A property of another scope's model gives it.</summary>
    Property,
}
