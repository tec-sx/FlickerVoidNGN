using System;
using System.Globalization;
using System.Numerics;

using Microsoft.Extensions.Logging;

using Straylight.Engine.Managers.Sound.Clips;
using Straylight.Engine.Managers.Sound.Devices;
using Straylight.Engine.Managers.Sound.Mixing;
using Straylight.Engine.Managers.Sound.Spatial;
using Straylight.Engine.Managers.Sound.Voices;
using Straylight.Engine.Services.Configuration;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Memory;
using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Managers.Sound;

/// <summary>
/// The mixer, the output device, 3D direction and decoding. It plays the voices it is handed: every call becomes a command for the
/// sound thread, so no caller touches the mixer. A clip's voice is rows of numbers the mixer reads itself; only a sound source is
/// called, once a block. Called from the main thread only.
/// </summary>
public sealed class SoundManager : IDisposable
{
    public const int MaxVoices = 64;

    public const int BusCount = 6;

    /// <summary>The <c>audio.</c> variables: a volume for each bus and the limiter.</summary>
    public readonly SoundSettings Settings;

    private readonly LogCategory _log;
    private readonly ResourceManager _resources;
    private readonly ClipStore _clips;
    private readonly Spatializer _spatializer;
    private readonly Mixer _mixer;
    private readonly VoiceSlots _slots = new VoiceSlots();
    private readonly AudioDevice? _device;
    private readonly bool _hasDevice;
    private readonly VoiceHandle[] _finished = new VoiceHandle[MaxVoices];
    private readonly float[] _busGain = new float[BusCount];
    private readonly float[] _busCutoff = new float[BusCount];
    private int _finishedCount;
    private int _refused;
    private int _dropped;
    private bool _refusedTold;
    private bool _droppedTold;
    private bool _disposed;

    /// <summary>
    /// Declares the <c>audio.</c> variables (taking what the settings files gave) and the <c>.wav</c> and <c>.ogg</c> files, and opens
    /// the device when the options ask. Where no device opens, SDL's dummy driver keeps the pace instead, so voices still end.
    /// </summary>
    public SoundManager(SoundOptions options, ResourceManager resources, ConfigurationManager configuration, MemoryManager memory, LogCategory log)
    {
        _log = log;
        _resources = resources;
        for (int bus = 0; bus < BusCount; bus++)
        {
            _busGain[bus] = 1;
            _busCutoff[bus] = AudioFormat.NoCutoff;
        }

        _clips = new ClipStore(memory);
        SoundClipLoader loader = new SoundClipLoader(_clips, memory);
        string[] extensions = new string[] { ".wav", ".ogg" };
        ResourceType<SoundClip> clipType = ResourceType.Binary("Sound", loader, extensions);
        resources.Register(clipType);
        Settings = new SoundSettings();
        Settings.Register(configuration);
        _spatializer = new Spatializer(options.HeadRelated, log);
        _mixer = new Mixer(_spatializer);
        ApplySettings();
        Settings.Changed += ApplySettings;
        if (options.OpenDevice)
        {
            _device = OpenDevice(options, out _hasDevice);
        }
    }

    /// <summary>Whether the sound is heard: false where no device opened (SDL's dummy driver then keeps the pace) and when none was asked for.</summary>
    public bool HasDevice => _hasDevice;

    /// <summary>Whether a device pulls the sound, one that plays to nowhere included.</summary>
    internal bool IsPulled
    {
        get
        {
            return _device != null;
        }
    }

    /// <summary>Whether 3D voices are head-related through Steam Audio; false: panned left and right.</summary>
    public bool IsHeadRelated
    {
        get
        {
            return _spatializer.HeadRelated;
        }
    }

    /// <summary>The frames played so far: the clock start frames and the music's grid count on.</summary>
    public long Position
    {
        get
        {
            return _mixer.Position;
        }
    }

    /// <summary>The voices started and not yet told as ended.</summary>
    public int VoicesPlaying
    {
        get
        {
            return _slots.Taken;
        }
    }

    /// <summary>The voices that ended (played out, stopped, or failed) before the last <see cref="Update"/>, which the owner walks.</summary>
    public ReadOnlySpan<VoiceHandle> Finished
    {
        get
        {
            return new ReadOnlySpan<VoiceHandle>(_finished, 0, _finishedCount);
        }
    }

    /// <summary>A <c>.wav</c> or <c>.ogg</c> file decoded into memory, read the first time and kept by the Resource Manager.</summary>
    public SoundClip LoadClip(string path)
    {
        return _resources.Load<SoundClip>(path);
    }

    /// <summary>A clip holding a copy of the samples: one channel, or two interleaved.</summary>
    public SoundClip CreateClip(ReadOnlySpan<float> samples, int channels, int sampleRate)
    {
        return _clips.Create(samples, channels, sampleRate);
    }

    /// <summary>Plays a clip, which the mixer reads itself; <see cref="VoiceHandle.None"/> when all 64 voices are taken.</summary>
    public VoiceHandle Play(SoundClip clip, in VoiceDescription voice)
    {
        if (clip.IsDisposed)
        {
            throw new ObjectDisposedException(nameof(SoundClip), "A disposed clip cannot be played.");
        }

        if (voice.Pitch <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(voice), "A clip's pitch is above 0.");
        }

        VoiceHandle handle = Start(clip, null, in voice);
        if (!handle.IsNone)
        {
            _slots.SetClip(handle.Slot, clip);
            clip.AddVoice();
        }

        return handle;
    }

    /// <summary>Plays a sound source, which the mixer calls once a block; <see cref="VoiceHandle.None"/> when all 64 voices are taken.</summary>
    public VoiceHandle Play(ISoundSource source, in VoiceDescription voice)
    {
        return Start(null, source, in voice);
    }

    /// <summary>Moves a voice's gains and cutoff to new ones over the next block.</summary>
    public void SetVoice(VoiceHandle voice, float left, float right, float cutoff = AudioFormat.NoCutoff)
    {
        if (!_slots.IsCurrent(voice))
        {
            return;
        }

        MixerCommand command = new MixerCommand();
        command.Kind = MixerCommandKind.SetVoice;
        command.Slot = voice.Slot;
        command.A = left;
        command.B = right;
        command.C = cutoff;
        Send(in command);
    }

    /// <summary>
    /// Where a 3D voice is heard from: the direction from the listener to the sound in the listener's axes (x right, y up, z behind, so
    /// -z is ahead), and its gain, such as its fall with distance. Its owner sets both each frame.
    /// </summary>
    public void SetDirection(VoiceHandle voice, Vector3 direction, float gain)
    {
        if (!_slots.IsCurrent(voice))
        {
            return;
        }

        MixerCommand command = new MixerCommand();
        command.Kind = MixerCommandKind.SetDirection;
        command.Slot = voice.Slot;
        command.A = direction.X;
        command.B = direction.Y;
        command.C = direction.Z;
        command.D = gain;
        Send(in command);
    }

    /// <summary>Fades a voice out over the seconds and ends it; a voice not started yet ends at once.</summary>
    public void Stop(VoiceHandle voice, float fadeSeconds = 0.05f)
    {
        if (!_slots.IsCurrent(voice))
        {
            return;
        }

        MixerCommand command = new MixerCommand();
        command.Kind = MixerCommandKind.Stop;
        command.Slot = voice.Slot;
        command.Frames = (long)MathF.Round(fadeSeconds * AudioFormat.SampleRate);
        Send(in command);
    }

    /// <summary>Fades a voice out over the frames from the mixer frame <paramref name="atFrame"/> on and ends it; a voice that starts no sooner never sounds.</summary>
    public void StopAt(VoiceHandle voice, long atFrame, long fadeFrames)
    {
        if (!_slots.IsCurrent(voice))
        {
            return;
        }

        MixerCommand command = new MixerCommand();
        command.Kind = MixerCommandKind.StopAt;
        command.Slot = voice.Slot;
        command.Frame = atFrame;
        command.Frames = fadeFrames;
        Send(in command);
    }

    /// <summary>Whether the voice plays still, or waits for its start: true until the <see cref="Update"/> that lists it in <see cref="Finished"/>.</summary>
    public bool IsPlaying(VoiceHandle voice)
    {
        return _slots.IsCurrent(voice);
    }

    /// <summary>A bus's gain and low-pass cutoff, under its <c>audio.</c> volume, reached over the next block.</summary>
    public void SetBus(AudioBusType bus, float gain, float cutoff = AudioFormat.NoCutoff)
    {
        _busGain[(int)bus] = gain;
        _busCutoff[(int)bus] = cutoff;
        SendBus(bus);
    }

    /// <summary>Holds a bus's voices where they are, silent, or lets them go on.</summary>
    public void PauseBus(AudioBusType bus, bool paused)
    {
        MixerCommand command = new MixerCommand();
        command.Kind = MixerCommandKind.PauseBus;
        command.Bus = bus;
        if (paused)
        {
            command.Flags = MixerCommand.PausedFlag;
        }

        Send(in command);
    }

    /// <summary>The room the world's buses (ambience, effects and dialogue) ring in: the wet mix, how big it is (0 to 1) and how dull its walls are (0 to 1).</summary>
    public void SetReverb(float wet, float size, float damping)
    {
        MixerCommand command = new MixerCommand();
        command.Kind = MixerCommandKind.SetReverb;
        command.A = wet;
        command.B = size;
        command.C = damping;
        Send(in command);
    }

    /// <summary>Fills the caller's meters: the peaks of the voices and the buses, the limiter's lowest gain and the device's timing, since the last take.</summary>
    public void TakeMeters(SoundMeters meters)
    {
        _mixer.TakePeaks(meters.VoicePeaks, meters.BusPeaks);
        meters.Limit = _mixer.TakeLimit();
        if (_device != null)
        {
            meters.Timing = _device.TakeTiming();
        }
        else
        {
            meters.Timing = new AudioTimingReport();
        }
    }

    /// <summary>Once a frame on the main thread: takes the voices that ended into <see cref="Finished"/> and frees their slots.</summary>
    public void Update()
    {
        _finishedCount = 0;
        int slot;
        while (_mixer.Ended.TryTake(out slot))
        {
            VoiceHandle handle = _slots.HandleOf(slot);
            SoundClip? clip = _slots.Release(slot);
            if (clip != null)
            {
                clip.RemoveVoice();
            }

            _finished[_finishedCount] = handle;
            _finishedCount++;
        }

        Exception? failure = _mixer.TakeFailure();
        if (failure != null)
        {
            _log.Write(LogLevel.Error, "A sound source failed, so its voice ended.", failure);
        }

        TellRefused();
        TellDropped();
    }

    /// <summary>Without a device, the caller pulls the next frames of interleaved stereo itself, as a device would.</summary>
    public void Render(Span<float> stereo)
    {
        if (_device != null)
        {
            throw new InvalidOperationException("A device pulls the sound; Render is for a Sound Manager without one.");
        }

        if ((stereo.Length & 1) != 0)
        {
            throw new ArgumentException("Stereo has two samples in every frame.", nameof(stereo));
        }

        _mixer.Render(stereo);
    }

    /// <summary>Stops the device, then frees the spatializer and every clip left.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Settings.Changed -= ApplySettings;
        if (_device != null)
        {
            _device.Dispose();
        }

        _spatializer.Dispose();
        _clips.FreeAll();
    }

    private AudioDevice? OpenDevice(SoundOptions options, out bool heard)
    {
        heard = false;
        string problem;
        AudioDevice? device = AudioDevice.TryOpen(_mixer, options.BufferFrames, options.Driver, out problem);
        if (device != null)
        {
            heard = device.Driver != "dummy";
            string message = string.Format(CultureInfo.InvariantCulture, "Sound plays through SDL's {0} driver, {1} frames at a time.", device.Driver, device.BufferFrames);
            _log.Write(LogLevel.Information, message);
            return device;
        }

        string silent = "No sound device could be opened, so the game is silent: " + problem;
        _log.Write(LogLevel.Warning, silent);
        if (options.Driver == "dummy")
        {
            return null;
        }

        string dummyProblem;
        device = AudioDevice.TryOpen(_mixer, options.BufferFrames, "dummy", out dummyProblem);
        if (device == null)
        {
            string lost = "SDL's dummy driver did not open either, so voices never end: " + dummyProblem;
            _log.Write(LogLevel.Error, lost);
        }

        return device;
    }

    private VoiceHandle Start(SoundClip? clip, ISoundSource? source, in VoiceDescription voice)
    {
        VoiceHandle handle = _slots.Take();
        if (handle.IsNone)
        {
            _refused++;
            return handle;
        }

        MixerCommand command = new MixerCommand();
        command.Kind = MixerCommandKind.Play;
        command.Bus = voice.Bus;
        command.Slot = handle.Slot;
        command.A = voice.Left;
        command.B = voice.Right;
        command.C = voice.Cutoff;
        command.D = voice.Pitch;
        command.Frame = voice.StartFrame;
        command.Frames = voice.FadeInFrames;
        command.Clip = clip;
        command.Source = source;
        if (voice.Loops)
        {
            command.Flags |= MixerCommand.LoopsFlag;
        }

        if (voice.Spatial)
        {
            command.Flags |= MixerCommand.SpatialFlag;
        }

        if (voice.CatchUp)
        {
            command.Flags |= MixerCommand.CatchUpFlag;
        }

        if (!Send(in command))
        {
            _slots.Release(handle.Slot);
            return VoiceHandle.None;
        }

        return handle;
    }

    private bool Send(in MixerCommand command)
    {
        bool sent = _mixer.Commands.TryAdd(in command);
        if (!sent)
        {
            _dropped++;
        }

        return sent;
    }

    private void SendBus(AudioBusType bus)
    {
        float volume = Settings.GetVolume(bus);
        MixerCommand command = new MixerCommand();
        command.Kind = MixerCommandKind.SetBus;
        command.Bus = bus;
        command.A = volume * _busGain[(int)bus];
        command.B = _busCutoff[(int)bus];
        Send(in command);
    }

    private void ApplySettings()
    {
        if (_disposed)
        {
            return;
        }

        for (int bus = 0; bus < BusCount; bus++)
        {
            SendBus((AudioBusType)bus);
        }

        MixerCommand limiter = new MixerCommand();
        limiter.Kind = MixerCommandKind.SetLimiter;
        limiter.A = Settings.GetLimiterInput();
        limiter.B = Settings.GetCeiling();
        Send(in limiter);
    }

    /// <summary>Tells once of plays refused for want of a voice, until a frame passes without one.</summary>
    private void TellRefused()
    {
        if (_refused == 0)
        {
            _refusedTold = false;
            return;
        }

        if (!_refusedTold)
        {
            string message = string.Format(CultureInfo.InvariantCulture, "{0} sounds were not played: all {1} voices were taken.", _refused, MaxVoices);
            _log.Write(LogLevel.Warning, message);
            _refusedTold = true;
        }

        _refused = 0;
    }

    /// <summary>Tells once of commands lost to a full queue, until a frame passes without one.</summary>
    private void TellDropped()
    {
        if (_dropped == 0)
        {
            _droppedTold = false;
            return;
        }

        if (!_droppedTold)
        {
            string message = string.Format(CultureInfo.InvariantCulture, "{0} sound commands were lost: the sound thread took none for {1} of them.", _dropped, Mixer.CommandCapacity);
            _log.Write(LogLevel.Warning, message);
            _droppedTold = true;
        }

        _dropped = 0;
    }
}
