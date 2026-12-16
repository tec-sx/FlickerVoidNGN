using Straylight.Engine.Managers.Sound;

namespace Straylight.Editor.Music.Files;

/// <summary>What a <see cref="MixState"/> does to one bus: scales its volume and, below the cutoff, dulls it.</summary>
public sealed class MixDuck
{
    public AudioBusType Bus { get; set; } = AudioBusType.Music;

    public float Gain { get; set; } = 1;

    /// <summary>The low-pass cutoff in hertz; 20000 leaves the bus unfiltered.</summary>
    public float Cutoff { get; set; } = AudioFormat.NoCutoff;
}
