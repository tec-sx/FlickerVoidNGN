namespace Straylight.Engine.Managers.Sound.Mixing;

/// <summary>
/// One order from the main thread, taken by the sound thread before its next block. The four numbers and the two frame counts mean
/// what the kind says, so every order is the same 56 bytes and the queue is one array of them.
/// </summary>
internal struct MixerCommand
{
    public const byte LoopsFlag = 1;
    public const byte SpatialFlag = 2;
    public const byte CatchUpFlag = 4;
    public const byte PausedFlag = 8;

    public MixerCommandKind Kind;
    public AudioBusType Bus;
    public byte Flags;
    public int Slot;

    /// <summary>Play: left, right, cutoff, pitch. SetVoice: left, right, cutoff. SetDirection: x, y, z, gain. SetBus: gain, cutoff. SetReverb: wet, size, damping. SetLimiter: input gain, ceiling.</summary>
    public float A;
    public float B;
    public float C;
    public float D;

    /// <summary>Play: the start frame. StopAt: the frame the fade starts on.</summary>
    public long Frame;

    /// <summary>Play: the frames of the fade in. Stop and StopAt: the frames of the fade out.</summary>
    public long Frames;

    public SoundClip? Clip;
    public ISoundSource? Source;
}
