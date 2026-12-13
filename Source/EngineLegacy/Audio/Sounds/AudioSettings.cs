using FlickerVoid.EngineLegacy.Audio.Mixing;
using FlickerVoid.EngineLegacy.Runtime.Debugging;

namespace FlickerVoid.EngineLegacy.Audio.Sounds;

/// <summary>The volumes as console variables (<c>audio.</c>), which the settings file sets and the audio system follows.</summary>
public sealed class AudioSettings
{
    /// <summary>The limiter's ceiling unless the settings say otherwise: a tenth of a decibel under full scale, so the mix never reaches it.</summary>
    public const float DefaultCeilingDecibels = -0.1f;

    public AudioSettings()
    {
        Variables = [Master, Music, Ambience, Effects, Dialogue, Interface];
        foreach (ConsoleVariable<float> variable in Variables)
        {
            variable.Changed += HandleChanged;
        }

        LimiterInput.Changed += HandleChanged;
        LimiterCeiling.Changed += HandleChanged;
    }

    /// <summary>Raised when any of the variables is set.</summary>
    public event Action? Changed;

    public ConsoleVariable<float> Master { get; } = ConsoleVariable.Create("audio.Master", "The volume of everything, from 0 to 1.", 1f);

    public ConsoleVariable<float> Music { get; } = ConsoleVariable.Create("audio.Music", "The volume of the music, from 0 to 1.", 1f);

    public ConsoleVariable<float> Ambience { get; } = ConsoleVariable.Create("audio.Ambience", "The volume of the ambience, from 0 to 1.", 1f);

    public ConsoleVariable<float> Effects { get; } = ConsoleVariable.Create("audio.Effects", "The volume of the world's sounds, from 0 to 1.", 1f);

    public ConsoleVariable<float> Dialogue { get; } = ConsoleVariable.Create("audio.Dialogue", "The volume of voices, from 0 to 1.", 1f);

    public ConsoleVariable<float> Interface { get; } = ConsoleVariable.Create("audio.Interface", "The volume of the interface's sounds, from 0 to 1.", 1f);

    /// <summary>The volumes, one for each bus in the order of <see cref="AudioBusType"/>.</summary>
    public IReadOnlyList<ConsoleVariable<float>> Variables { get; }

    public ConsoleVariable<float> LimiterInput { get; } = ConsoleVariable.Create("audio.LimiterInput", "The decibels the whole mix is raised or lowered by before the limiter, from -24 to 24.", 0f);

    public ConsoleVariable<float> LimiterCeiling { get; } = ConsoleVariable.Create("audio.LimiterCeiling", "The loudest the mix may get, in decibels from -24 to 0.", DefaultCeilingDecibels);

    /// <summary>The limiter's input as a gain, held between -24 and +24 dB.</summary>
    public float GetLimiterInput()
    {
        float decibels = Math.Clamp(LimiterInput.Value, -24, 24);
        return MathF.Pow(10, decibels / 20);
    }

    /// <summary>The limiter's ceiling as a gain, held between -24 dB and full scale.</summary>
    public float GetCeiling()
    {
        float decibels = Math.Clamp(LimiterCeiling.Value, -24, 0);
        return MathF.Pow(10, decibels / 20);
    }

    /// <summary>The volume of a bus, held between 0 and 1.</summary>
    public float GetVolume(AudioBusType bus)
    {
        float volume = Variables[(int)bus].Value;
        return Math.Clamp(volume, 0, 1);
    }

    public void Register(IDebugConsole console)
    {
        foreach (ConsoleVariable<float> variable in Variables)
        {
            console.Add(variable);
        }

        console.Add(LimiterInput);
        console.Add(LimiterCeiling);
    }

    private void HandleChanged(float value)
    {
        Changed?.Invoke();
    }
}
