using System.Collections.Generic;
using Straylight.Framework.Elements.Tree;

namespace Straylight.Framework.Elements.Controls;

/// <summary>A list whose items' elements lie in an Each: the list as the model gave it, and the block of each item.</summary>
internal sealed class ListControl : ElementControl
{
    public object? List;
    public readonly List<int> Blocks = new List<int>();

    /// <summary>Whether the list may have other items than the blocks.</summary>
    public bool IsStale;
}
