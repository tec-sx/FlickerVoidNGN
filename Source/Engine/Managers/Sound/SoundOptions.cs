namespace Straylight.Engine.Managers.Sound;

/// <summary>What the Sound Manager opens.</summary>
public sealed class SoundOptions
{
    /// <summary>Plays through the default output device; without one the owner pulls the sound with <see cref="SoundManager.Render"/>.</summary>
    public bool OpenDevice;

    /// <summary>The frames the device asks for at a time, a power of two: short to answer fast, long to ride out a busy program.</summary>
    public int BufferFrames = AudioFormat.BlockFrames * 2;

    /// <summary>SDL's audio driver in place of the system's, such as <c>dummy</c>, which plays to nowhere at the real pace.</summary>
    public string? Driver;

    /// <summary>Whether 3D voices are head-related through Steam Audio where its library is present; false pans them left and right.</summary>
    public bool HeadRelated = true;

    /// <summary>Whether the limiter reads the mix 1.5 ms ahead, so its gain is down as a peak arrives, for that much delay; false cuts within the peak's sample.</summary>
    public bool LimiterReadsAhead = true;
}
