using System;

namespace Straylight.Engine.Managers.Sound;

/// <summary>
/// Sound that is not a plain clip: a stream, a stretched sound, the music's loops. The mixer calls it once for each block of 256 frames,
/// on the sound thread, so it must neither allocate nor lock.
/// </summary>
public interface ISoundSource
{
    /// <summary>Fills <paramref name="stereo"/> with interleaved frames at the mixer's rate and returns how many it wrote; fewer than asked means it ended.</summary>
    int Read(Span<float> stereo);
}
