using System;

namespace Straylight.Engine.Managers.Sound;

/// <summary>
/// Makes a clip's samples from its first frame to its last, a step at a time, such as a file's decoder or a stretch of another clip.
/// The background thread takes the steps, or whoever needs a frame that is not made yet; never two at once.
/// </summary>
public abstract class ClipFiller : IDisposable
{
    /// <summary>
    /// Fills the next frames, about a thousand, of the clip's <paramref name="samples"/> (all of them, interleaved by channel) from the
    /// frame <paramref name="ready"/> on, and returns how many it filled: 0 when there are no more, which leaves the rest silent.
    /// </summary>
    public abstract int Fill(Span<float> samples, int ready);

    /// <summary>Lets go of what it read from, once the last frame is made or the clip is freed before that.</summary>
    public abstract void Dispose();
}
