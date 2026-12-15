using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Presentation.Direction.Sequences;

/// <summary>
/// A named value a track can drive, registered under a tag (<see cref="SequenceTargets"/>): each frame a track plays, its target is
/// set its value on the track's subject, and told the marks it passes. Direction's own aim at its tools; extensions and kits add
/// theirs. Pattern: Strategy.
/// </summary>
public abstract class SequenceTarget
{
    /// <summary>The track's value on its subject this frame; a subject the target can't move is left alone.</summary>
    public abstract void Set(Entity subject, float value);

    /// <summary>A mark of the track was passed.</summary>
    public virtual void Mark(Entity subject, Tag mark)
    {
    }
}
