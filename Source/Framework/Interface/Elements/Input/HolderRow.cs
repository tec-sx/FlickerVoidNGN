using Straylight.Framework.Elements.Tree;

namespace Straylight.Framework.Elements.Input;

/// <summary>A part of a view that keeps the focus to itself while it shows, and what had the focus before.</summary>
internal struct HolderRow
{
    public ElementHandle Holder;
    public ElementHandle ReturnTo;
}
