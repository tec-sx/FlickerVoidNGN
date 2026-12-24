using Straylight.Framework.Elements.Models;
using Straylight.Framework.Elements.Tree;

namespace Straylight.Framework.Elements.Controls;

/// <summary>A model shown by the view made for it.</summary>
internal sealed class ShowControl : ElementControl
{
    public ViewModel? Model;

    /// <summary>The view's file, where the tag names it.</summary>
    public string? View;

    /// <summary>The view shown and its elements; none while there is no model.</summary>
    public ViewPlan? Plan;
    public int Block = ElementTree.None;

    public bool IsStale = true;
}
