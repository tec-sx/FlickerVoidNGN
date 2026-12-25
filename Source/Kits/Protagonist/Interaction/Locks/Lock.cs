using Straylight.Framework.Texts;

namespace Straylight.Kits.Interaction.Locks;

/// <summary>A lock on a thing, a row of the <c>lock</c> kind: whether it is locked, and what a locked offer says it needs.</summary>
public struct Lock
{
    public bool Locked;
    public LocalizedText Needs;
}
