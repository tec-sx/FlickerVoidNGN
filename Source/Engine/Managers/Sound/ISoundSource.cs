using System;

namespace Straylight.Engine.Managers.Sound;

/// <summary>
/// Sound that is not a plain clip: a stream, a stretched sound, the music's loops. The mixer calls it once for each block of 256 frames,
/// on the sound thread, so it must neither allocate nor lock.
/// </summary>
public interface ISoundSource
{
    /// <summary>The clip it reads, whose samples the voice playing it then keeps until it ends; null when it reads none.</summary>
    SoundClip? Clip { get; }

    /// <summary>Fills <paramref name="stereo"/> with interleaved frames at the mixer's rate and returns how many it wrote; fewer than asked means it ended.</summary>
    int Read(Span<float> stereo);

    /// <summary>
    /// Moves on by up to that many frames without giving them, for a voice that starts late, and returns how many it passed; 0 means
    /// it has ended. A source that can only pass frames by working through them passes what a block's time allows and is asked again
    /// in the next block for the rest, so it never holds the sound thread.
    /// </summary>
    long Skip(long frames);
}
