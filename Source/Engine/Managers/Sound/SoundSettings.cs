using System;

using Straylight.Engine.Services.Configuration;

namespace Straylight.Engine.Managers.Sound;

/// <summary>The volumes, the limiter and the output device as configuration variables (<c>audio.</c>), which settings files keep and the Sound Manager follows.</summary>
public sealed class SoundSettings
{
    /// <summary>The limiter's ceiling unless the settings say otherwise: a tenth of a decibel under full scale, so the mix never reaches it.</summary>
    public const float DefaultCeilingDecibels = -0.1f;

    public readonly ConfigVariable Master;
    public readonly ConfigVariable Music;
    public readonly ConfigVariable Ambience;
    public readonly ConfigVariable Effects;
    public readonly ConfigVariable Dialogue;
    public readonly ConfigVariable Interface;
    public readonly ConfigVariable LimiterInput;
    public readonly ConfigVariable LimiterCeiling;

    /// <summary>The output device by its name in <see cref="SoundManager.GetDevices"/>; empty is the system's own.</summary>
    public readonly ConfigVariable Device;

    private readonly ConfigVariable[] _volumes;

    public SoundSettings()
    {
        Master = ConfigVariable.CreateNumber("audio.Master", "The volume of everything, from 0 to 1.", 1, 0, 1);
        Music = ConfigVariable.CreateNumber("audio.Music", "The volume of the music, from 0 to 1.", 1, 0, 1);
        Ambience = ConfigVariable.CreateNumber("audio.Ambience", "The volume of the ambience, from 0 to 1.", 1, 0, 1);
        Effects = ConfigVariable.CreateNumber("audio.Effects", "The volume of the world's sounds, from 0 to 1.", 1, 0, 1);
        Dialogue = ConfigVariable.CreateNumber("audio.Dialogue", "The volume of voices, from 0 to 1.", 1, 0, 1);
        Interface = ConfigVariable.CreateNumber("audio.Interface", "The volume of the interface's sounds, from 0 to 1.", 1, 0, 1);
        LimiterInput = ConfigVariable.CreateNumber("audio.LimiterInput", "The decibels the whole mix is raised or lowered by before the limiter, from -24 to 24.", 0, -24, 24);
        LimiterCeiling = ConfigVariable.CreateNumber("audio.LimiterCeiling", "The loudest the mix may get, in decibels from -24 to 0.", DefaultCeilingDecibels, -24, 0);
        Device = ConfigVariable.CreateText("audio.Device", "The output device by name; empty is the system's own.", "");
        _volumes = new ConfigVariable[] { Master, Music, Ambience, Effects, Dialogue, Interface };
        for (int index = 0; index < _volumes.Length; index++)
        {
            _volumes[index].Changed += OnChanged;
        }

        LimiterInput.Changed += OnChanged;
        LimiterCeiling.Changed += OnChanged;
    }

    /// <summary>Raised when any of the variables is set.</summary>
    public event Action? Changed;

    /// <summary>The volumes, one for each bus in the order of <see cref="AudioBusType"/>.</summary>
    public ReadOnlySpan<ConfigVariable> Volumes
    {
        get
        {
            return _volumes;
        }
    }

    public void Register(ConfigurationManager configuration)
    {
        for (int index = 0; index < _volumes.Length; index++)
        {
            configuration.Add(_volumes[index]);
        }

        configuration.Add(LimiterInput);
        configuration.Add(LimiterCeiling);
        configuration.Add(Device);
    }

    /// <summary>The volume of a bus, which its variable keeps from 0 to 1.</summary>
    public float GetVolume(AudioBusType bus)
    {
        return _volumes[(int)bus].Number;
    }

    /// <summary>The limiter's input as a gain; its variable keeps it from -24 to +24 dB.</summary>
    public float GetLimiterInput()
    {
        return MathF.Pow(10, LimiterInput.Number / 20);
    }

    /// <summary>The limiter's ceiling as a gain; its variable keeps it from -24 dB to full scale.</summary>
    public float GetCeiling()
    {
        return MathF.Pow(10, LimiterCeiling.Number / 20);
    }

    private void OnChanged(ConfigVariable variable)
    {
        if (Changed != null)
        {
            Changed();
        }
    }
}
