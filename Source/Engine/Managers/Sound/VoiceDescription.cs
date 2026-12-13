namespace Straylight.Engine.Managers.Sound;

/// <summary>How a voice starts: its bus, its gain to each ear, its filter, when it starts and how it plays.</summary>
public struct VoiceDescription
{
    public AudioBusType Bus;

    public float Left;

    public float Right;

    /// <summary>The low-pass cutoff in hertz; <see cref="AudioFormat.NoCutoff"/> leaves the voice unfiltered.</summary>
    public float Cutoff;

    /// <summary>For a clip, how fast it plays: 2 is twice as fast and an octave up. A sound source plays at its own rate.</summary>
    public float Pitch;

    /// <summary>The mixer frame the voice starts on (see <see cref="SoundManager.Position"/>); one that has passed starts it at once.</summary>
    public long StartFrame;

    /// <summary>The frames the voice fades in over from its start.</summary>
    public long FadeInFrames;

    /// <summary>For a clip, whether it starts again from its beginning when it ends. A sound source loops itself.</summary>
    public bool Loops;

    /// <summary>A 3D voice: heard from the direction <see cref="SoundManager.SetDirection"/> gives it, straight ahead until then.</summary>
    public bool Spatial;

    /// <summary>For a start frame that has passed, whether the voice starts where it would be by now, so it stays on the grid it was put on.</summary>
    public bool CatchUp;

    /// <summary>A voice on the bus at full gain to both ears, unfiltered, at its own pitch, starting at once.</summary>
    public VoiceDescription(AudioBusType bus)
    {
        Bus = bus;
        Left = 1;
        Right = 1;
        Cutoff = AudioFormat.NoCutoff;
        Pitch = 1;
        StartFrame = 0;
        FadeInFrames = 0;
        Loops = false;
        Spatial = false;
        CatchUp = false;
    }
}
