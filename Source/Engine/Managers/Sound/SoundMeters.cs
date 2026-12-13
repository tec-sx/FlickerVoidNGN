namespace Straylight.Engine.Managers.Sound;

/// <summary>What a mixer panel or a debug page reads: the reader makes one and has <see cref="SoundManager.TakeMeters"/> fill it each frame.</summary>
public sealed class SoundMeters
{
    /// <summary>The loudest sample of each voice since the last take, by <see cref="VoiceHandle.Slot"/>; 0 for a slot not playing.</summary>
    public readonly float[] VoicePeaks = new float[SoundManager.MaxVoices];

    /// <summary>The loudest sample of each bus after its gain since the last take, by <see cref="AudioBusType"/>.</summary>
    public readonly float[] BusPeaks = new float[SoundManager.BusCount];

    /// <summary>The lowest gain the master's limiter turned the mix down to since the last take; 1 when it never had to.</summary>
    public float Limit;

    /// <summary>How the device kept up; empty without a device.</summary>
    public AudioTimingReport Timing;

    public float GetPeak(VoiceHandle voice)
    {
        return VoicePeaks[voice.Slot];
    }
}
