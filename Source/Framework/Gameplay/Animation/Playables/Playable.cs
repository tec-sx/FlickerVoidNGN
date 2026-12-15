using System;

using Straylight.Framework.Gameplay.Animation.Poses;

namespace Straylight.Framework.Gameplay.Animation.Playables;

/// <summary>
/// What game code plays into a pose graph's scope: a clip or a blend space. A playable is shared by everyone playing it; what one
/// character's play remembers is a <see cref="SamplerState"/> its scope keeps, so a play steps, samples, and is saved and restored
/// as plain data.
/// </summary>
public abstract class Playable
{
    /// <summary>Steps the play on by <paramref name="seconds"/>, adding the events it passes to the context.</summary>
    public abstract void Step(ref SamplerState state, float seconds, PlayableContext context);

    /// <summary>Whether the play has played to its end and holds there; a loop never has.</summary>
    public virtual bool IsDone(in SamplerState state)
    {
        return false;
    }

    /// <summary>Writes the play's pose into the output, decoding only the joints <paramref name="need"/> weighs above 0, or all for an empty one.</summary>
    public abstract void Sample(in SamplerState state, PoseBuffer output, ReadOnlySpan<float> need, PlayableContext context);
}
