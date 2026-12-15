using Straylight.Engine.Managers.Sound;

namespace Straylight.Framework.Presentation.Audio;

/// <summary>What a mix state does to one bus while it holds: scales its gain and dulls it below a cutoff.</summary>
public readonly struct MixDuck
{
    public readonly AudioBusType Bus;
    public readonly float Gain;

    /// <summary>The low-pass cutoff in hertz; <see cref="AudioFormat.NoCutoff"/> leaves the bus unfiltered.</summary>
    public readonly float Cutoff;

    public MixDuck(AudioBusType bus, float gain, float cutoff)
    {
        Bus = bus;
        Gain = gain;
        Cutoff = cutoff;
    }
}
