using Straylight.Engine.Managers.Sound;
using Straylight.Framework.Presentation.Audio.Tests;

namespace Straylight.Framework.Presentation.Audio.Tempo.Tests;

/// <summary>Makes sources on a pattern over constant or rising clips, with fades of 10 frames, and reads them out.</summary>
internal sealed class ClipPatternSourceTestsBuilder : IDisposable
{
    public const int Declick = 10;

    private readonly TestSound _sound = new TestSound();

    public ClipPatternSource Constant(int frames, in ClipPattern pattern)
    {
        SoundClip clip = _sound.Constant(frames);
        return new ClipPatternSource(clip, in pattern, Declick);
    }

    public ClipPatternSource Ramp(int frames, in ClipPattern pattern)
    {
        SoundClip clip = _sound.Ramp(frames);
        return new ClipPatternSource(clip, in pattern, Declick);
    }

    public ClipPatternSource Over(SlowClip slow, in ClipPattern pattern)
    {
        SoundClip clip = slow.Create(_sound);
        return new ClipPatternSource(clip, in pattern, Declick);
    }

    /// <summary>The left side of the frames read.</summary>
    public static float[] Read(ClipPatternSource source, int frames, out int read)
    {
        float[] stereo = new float[frames * 2];
        read = source.Read(stereo);
        float[] left = new float[frames];
        for (int i = 0; i < frames; i++)
        {
            left[i] = stereo[i * 2];
        }

        return left;
    }

    public void Dispose()
    {
        _sound.Dispose();
    }
}
