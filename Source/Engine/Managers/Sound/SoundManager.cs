using System;
using System.Globalization;
using System.Numerics;

using Microsoft.Extensions.Logging;

using Straylight.Engine.Managers.Sound.Clips;
using Straylight.Engine.Managers.Sound.Devices;
using Straylight.Engine.Managers.Sound.Mixing;
using Straylight.Engine.Managers.Sound.Spatial;
using Straylight.Engine.Managers.Sound.Voices;
using Straylight.Engine.Managers.Threads;
using Straylight.Engine.Services.Common;
using Straylight.Engine.Services.Configuration;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Memory;
using Straylight.Engine.Services.Resources;
using Straylight.Engine.Services.Mathematics;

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
    private readonly ClipStore _clips;
    private readonly Spatializer _spatializer;
    private readonly Mixer _mixer;
    private const string OddNumber = "given a number that is not finite or a cutoff below 0";

    private readonly VoiceSlots _slots = new VoiceSlots();
    private readonly int _bufferFrames;
    private readonly string? _driver;
    private AudioDevice? _device;
    private bool _hasDevice;
    private readonly VoiceHandle[] _finished = new VoiceHandle[MaxVoices];
    private readonly float[] _busGain = new float[BusCount];
    private readonly float[] _busCutoff = new float[BusCount];
    private int _finishedCount;
    private int _refused;
    private int _dropped;

    // Commands that change the mix for good and found the queue full, in the order they were sent; room for every voice's stops
    // and every bus's settings, so it does not grow.
    private MixerCommand[] _waiting = new MixerCommand[256];
    private int _waitingCount;
    private int _waited;

    // The latest volumes, direction and pitch of each voice that found the queue full, a bit for each slot that has one: sent at the next
    // Update, so a sender that sends only changes is not left with a voice where it was.
    private readonly MixerCommand[] _lateVoice = new MixerCommand[MaxVoices];
    private readonly MixerCommand[] _lateDirection = new MixerCommand[MaxVoices];
    private ulong _lateVoices;
    private ulong _lateDirections;
    private readonly MixerCommand[] _latePitch = new MixerCommand[MaxVoices];
    private ulong _latePitches;
    private int _odd;
    private string _oddCall = "";
    private bool _refusedTold;
    private bool _droppedTold;
    private bool _oddTold;
    private bool _clearedTold;
    private bool _mixerFailureTold;
    private bool _lateTold;
    private bool _muted;
    private long _lateSeen;
    private bool _disposed;
    private readonly MainThread _thread = MainThread.Here();

    /// <summary>
    /// Declares the <c>audio.</c> variables (taking what the settings files gave) and the <c>.wav</c> and <c>.ogg</c> files, and opens
    /// the device when the options ask. Where no device opens, SDL's dummy driver keeps the pace instead, so voices still end.
    /// </summary>
    public SoundManager(SoundOptions options, ResourceManager resources, ConfigurationManager configuration, MemoryManager memory, ThreadManager threads, LogCategory log)
    {
        _log = log;
        for (int bus = 0; bus < BusCount; bus++)
        {
            _busGain[bus] = 1;
            _busCutoff[bus] = AudioFormat.NoCutoff;
        }

        _clips = new ClipStore(memory, resources, threads, log);
        SoundClipLoader loader = new SoundClipLoader(_clips, resources, memory);
        string[] extensions = new string[] { ".wav", ".ogg" };
        ResourceType<SoundClip> clipType = ResourceType.Binary("Sound", loader, extensions);
        resources.Register(clipType);
        Settings = new SoundSettings();
        Settings.Register(configuration);
        _spatializer = new Spatializer(options.HeadRelated, memory, log);
        _mixer = new Mixer(_spatializer, options.LimiterReadsAhead);
        ApplySettings();
        Settings.Changed += ApplySettings;
        _bufferFrames = options.BufferFrames;
        _driver = options.Driver;
        if (options.OpenDevice)
        {
            _device = OpenDevice();
            Settings.Device.Changed += OnDeviceChanged;
        }
    }

    /// <summary>The names of the output devices there are now, any of which <c>audio.Device</c> may name; none without a device.</summary>
    public string[] GetDevices()
    {
        if (_device == null)
        {
            return Array.Empty<string>();
        }

        return _device.GetNames();
    }

    /// <summary>Whether the sound is heard: false where no device opened (SDL's dummy driver then keeps the pace) and when none was asked for.</summary>
    public bool HasDevice => _hasDevice;

    /// <summary>Whether a device pulls the sound, one that plays to nowhere included.</summary>
    public bool IsPulled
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

    /// <summary>The frames the device takes at a time; a block without one.</summary>
    public int BufferFrames
    {
        get
        {
            if (_device is null)
            {
                return AudioFormat.BlockFrames;
            }

            return _device.BufferFrames;
        }
    }

    /// <summary>The voices kept on a grid (<see cref="VoiceDescription.CatchUp"/>) that were asked for after their start frame and lost their beginning, so far.</summary>
    public long LateStarts
    {
        get
        {
            return _mixer.LateStarts;
        }
    }

    /// <summary>The most frames one of them missed.</summary>
    public long LatestStart
    {
        get
        {
            return _mixer.LatestStart;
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

    /// <summary>A clip holding a copy of the samples, one channel or two interleaved, brought to the mixer's rate when theirs is another.</summary>
    public SoundClip CreateClip(ReadOnlySpan<float> samples, int channels, int sampleRate)
    {
        return _clips.Create(samples, channels, sampleRate);
    }

    /// <summary>A clip of that many frames at the mixer's rate, one channel or two interleaved, whose samples the filler, now the clip's, makes in the background.</summary>
    public SoundClip CreateClip(ClipFiller filler, int channels, int frames)
    {
        if (channels != 1 && channels != 2)
        {
            throw new ArgumentOutOfRangeException(nameof(channels), "A clip has one channel or two.");
        }

        return _clips.Create(filler, channels, AudioFormat.SampleRate, frames);
    }

    /// <summary>
    /// Plays a clip, which the mixer reads itself; <see cref="VoiceHandle.None"/> when all 64 voices are taken, the clip is disposed, or
    /// the voice holds a number the mix cannot take: one that is not finite, a cutoff below 0 or a pitch of 0 or less.
    /// </summary>
    public VoiceHandle Play(SoundClip clip, in VoiceDescription voice)
    {
        if (!IsPitch(voice.Pitch))
        {
            Refuse("Play, given a pitch that is not finite or not above 0");
            return VoiceHandle.None;
        }

        return Start(clip, clip, null, in voice);
    }

    /// <summary>
    /// Plays a sound source, which the mixer calls once a block; <see cref="VoiceHandle.None"/> when all 64 voices are taken, the clip
    /// it reads is disposed, or the voice holds a number that is not finite or a cutoff below 0.
    /// </summary>
    public VoiceHandle Play(ISoundSource source, in VoiceDescription voice)
    {
        SoundClip? read = source.Clip;
        return Start(read, null, source, in voice);
    }

    /// <summary>Moves a voice's gains and cutoff to new ones over the next block; numbers the mix cannot take leave it as it is.</summary>
    public void SetVoice(VoiceHandle voice, float left, float right, float cutoff = AudioFormat.NoCutoff)
    {
        if (!_slots.IsCurrent(voice))
        {
            return;
        }

        if (!IsGain(left) || !IsGain(right) || !IsCutoff(cutoff))
        {
            Refuse("SetVoice, " + OddNumber);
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

        if (!IsGain(direction.X) || !IsGain(direction.Y) || !IsGain(direction.Z) || !IsGain(gain))
        {
            Refuse("SetDirection, " + OddNumber);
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

    /// <summary>
    /// How fast a clip's voice plays from now, as <see cref="VoiceDescription.Pitch"/>, reached over a few blocks so it glides: an engine
    /// that follows its speed, a sound that passes by. A sound source plays at its own rate.
    /// </summary>
    public void SetPitch(VoiceHandle voice, float pitch)
    {
        if (!_slots.IsCurrent(voice))
        {
            return;
        }

        if (!IsPitch(pitch))
        {
            Refuse("SetPitch, given a pitch that is not finite or not above 0");
            return;
        }

        MixerCommand command = new MixerCommand();
        command.Kind = MixerCommandKind.SetPitch;
        command.Slot = voice.Slot;
        command.A = pitch;
        Send(in command);
    }

    /// <summary>Fades a voice out over the seconds and ends it; a voice not started yet ends at once, and so does one given a fade that is no time.</summary>
    public void Stop(VoiceHandle voice, float fadeSeconds = 0.05f)
    {
        if (!_slots.IsCurrent(voice))
        {
            return;
        }

        // A fade that is no time (not finite, or below 0) ends the voice at once: a call that is refused would leave it sounding.
        long fadeFrames = 0;
        if (Finite.Is(fadeSeconds) && fadeSeconds >= 0)
        {
            fadeFrames = (long)MathF.Round(fadeSeconds * AudioFormat.SampleRate);
        }
        else
        {
            Refuse("Stop, given a fade that is not finite or below 0 (the voice was stopped at once)");
        }

        MixerCommand command = new MixerCommand();
        command.Kind = MixerCommandKind.Stop;
        command.Slot = voice.Slot;
        command.Frames = fadeFrames;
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

    /// <summary>Everything silent, the volumes kept, as while the player has another window in front.</summary>
    public bool IsMuted
    {
        get
        {
            return _muted;
        }

        set
        {
            if (value != _muted)
            {
                _muted = value;
                SendBus(AudioBusType.Master);
            }
        }
    }

    /// <summary>A bus's gain and low-pass cutoff, under its <c>audio.</c> volume, reached over the next block.</summary>
    public void SetBus(AudioBusType bus, float gain, float cutoff = AudioFormat.NoCutoff)
    {
        if (!IsGain(gain) || !IsCutoff(cutoff))
        {
            Refuse("SetBus, " + OddNumber);
            return;
        }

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
        if (!IsGain(wet) || !IsGain(size) || !IsGain(damping))
        {
            Refuse("SetReverb, " + OddNumber);
            return;
        }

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
        _clips.Fill();
        SendWaiting();
        SendLate(_lateVoice, ref _lateVoices);
        SendLate(_lateDirection, ref _lateDirections);
        SendLate(_latePitch, ref _latePitches);
        _finishedCount = 0;
        int slot;
        while (_mixer.Ended.TryTake(out slot))
        {
            VoiceHandle handle = _slots.HandleOf(slot);
            ForgetLate(slot);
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

        int cleared = _mixer.TakeCleared();
        TellCleared(cleared);
        if (_device != null)
        {
            int failures;
            Exception? mixerFailure = _device.TakeFailure(out failures);
            TellMixerFailed(mixerFailure, failures);
            TellLate(_device.LateCallbacks);
        }

        TellRefused();
        TellDropped();
        TellOdd();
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
        Settings.Device.Changed -= OnDeviceChanged;
        if (_device != null)
        {
            _device.Dispose();
        }

        _spatializer.Dispose();
        _clips.FreeAll();
    }

    /// <summary>Closes the device and opens the one now named; the mixer keeps what it plays, which goes on after the gap.</summary>
    private void OnDeviceChanged(ConfigVariable variable)
    {
        if (_disposed || _device == null)
        {
            return;
        }

        _device.Dispose();
        _lateSeen = 0;
        _device = OpenDevice();
    }

    /// <summary>Opens the device <c>audio.Device</c> names, else the system's own, else SDL's dummy driver, which keeps the pace.</summary>
    private AudioDevice? OpenDevice()
    {
        _hasDevice = false;
        string name = Settings.Device.Text;
        string problem;
        AudioDevice? device = AudioDevice.TryOpen(_mixer, _bufferFrames, _driver, name, out problem);
        if (device == null && name.Length > 0)
        {
            string missing = "The sound device \"" + name + "\" could not be opened, so the system's own plays: " + problem;
            _log.Write(LogLevel.Warning, missing);
            name = "";
            device = AudioDevice.TryOpen(_mixer, _bufferFrames, _driver, name, out problem);
        }

        if (device != null)
        {
            _hasDevice = device.Driver != "dummy";
            string through = "the system's device";
            if (name.Length > 0)
            {
                through = "\"" + name + "\"";
            }

            string message = string.Format(CultureInfo.InvariantCulture, "Sound plays through {0} on SDL's {1} driver, {2} frames at a time.", through, device.Driver, device.BufferFrames);
            _log.Write(LogLevel.Information, message);
            return device;
        }

        string silent = "No sound device could be opened, so the game is silent: " + problem;
        _log.Write(LogLevel.Warning, silent);
        if (_driver == "dummy")
        {
            return null;
        }

        device = AudioDevice.TryOpen(_mixer, _bufferFrames, "dummy", "", out problem);
        if (device == null)
        {
            string lost = "SDL's dummy driver did not open either, so voices never end: " + problem;
            _log.Write(LogLevel.Error, lost);
        }

        return device;
    }

    // What is heard is a clip or a source; the clip kept while it is heard is that clip, or the one the source reads.
    private VoiceHandle Start(SoundClip? kept, SoundClip? clip, ISoundSource? source, in VoiceDescription voice)
    {
        if (kept != null && kept.IsDisposed)
        {
            Refuse("Play, given a disposed clip");
            return VoiceHandle.None;
        }

        if (!IsGain(voice.Left) || !IsGain(voice.Right) || !IsCutoff(voice.Cutoff))
        {
            Refuse("Play, " + OddNumber);
            return VoiceHandle.None;
        }

        VoiceHandle handle = _slots.Take();
        if (handle.IsNone)
        {
            _refused++;
            return handle;
        }

        ForgetLate(handle.Slot);
        if (kept != null)
        {
            kept.PrepareFrom(0);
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

        if (kept != null)
        {
            _slots.SetClip(handle.Slot, kept);
            kept.AddVoice();
        }

        return handle;
    }

    /// <summary>A gain, or any number the mix multiplies by: one that is finite.</summary>
    private static bool IsGain(float value)
    {
        return Finite.Is(value);
    }

    private static bool IsPitch(float value)
    {
        return Finite.Is(value) && value > 0;
    }

    /// <summary>A low-pass cutoff in hertz: finite and not below 0, where the filter would grow without end.</summary>
    private static bool IsCutoff(float value)
    {
        return Finite.Is(value) && value >= 0;
    }

    /// <summary>Counts a call that was not carried out; the first of a frame is named at the next <see cref="Update"/>.</summary>
    private void Refuse(string call)
    {
        if (_odd == 0)
        {
            _oddCall = call;
        }

        _odd++;
    }

    /// <summary>
    /// Puts a command in the queue to the sound thread. While the queue is full (the sound thread took none for a moment: a
    /// device that opened again, a breakpoint), a voice's volumes, direction and pitch are let go, as they come again, and so is a voice
    /// to start, which the caller is told of; a command that changes the mix for good (a stop, a bus, the room, the limiter) waits
    /// in <see cref="_waiting"/>, and so does every such command after it, so they arrive in their order.
    /// </summary>
    private bool Send(in MixerCommand command)
    {
        _thread.Assert();
        MixerCommandKind kind = command.Kind;
        if (kind == MixerCommandKind.SetVoice)
        {
            SendOrKeepLate(in command, _lateVoice, ref _lateVoices);
            return true;
        }

        if (kind == MixerCommandKind.SetDirection)
        {
            SendOrKeepLate(in command, _lateDirection, ref _lateDirections);
            return true;
        }

        if (kind == MixerCommandKind.SetPitch)
        {
            SendOrKeepLate(in command, _latePitch, ref _latePitches);
            return true;
        }

        bool waits = _waitingCount > 0;
        if (kind == MixerCommandKind.Play && waits)
        {
            // Sent ahead of a stop that waits, it could start in a slot the stop was meant for.
            _dropped++;
            return false;
        }

        if (!waits)
        {
            if (_mixer.Commands.TryAdd(in command))
            {
                return true;
            }

            if (kind == MixerCommandKind.Play)
            {
                _dropped++;
                return false;
            }
        }

        Wait(in command);
        return true;
    }

    /// <summary>Sends a voice's setting, or keeps it in place of the one kept for the voice; one sent drops the older one kept.</summary>
    private void SendOrKeepLate(in MixerCommand command, MixerCommand[] late, ref ulong bits)
    {
        ulong bit = 1UL << command.Slot;
        if (_mixer.Commands.TryAdd(in command))
        {
            bits &= ~bit;
            return;
        }

        _waited++;
        late[command.Slot] = command;
        bits |= bit;
    }

    private void SendLate(MixerCommand[] late, ref ulong bits)
    {
        ulong left = bits;
        while (left != 0)
        {
            int slot = BitOperations.TrailingZeroCount(left);
            left &= left - 1;
            if (!_mixer.Commands.TryAdd(in late[slot]))
            {
                return;
            }

            bits &= ~(1UL << slot);
        }
    }

    /// <summary>A slot given to a new voice, or one that ended, keeps no setting of the voice before.</summary>
    private void ForgetLate(int slot)
    {
        ulong bit = 1UL << slot;
        _lateVoices &= ~bit;
        _lateDirections &= ~bit;
        _latePitches &= ~bit;
    }

    /// <summary>
    /// Keeps a command for the next <see cref="Update"/>. A setting takes the place of the one of its kind that waits already
    /// (the same bus's, the same voice's), so the list never holds more than every voice's stops and every bus's settings.
    /// </summary>
    private void Wait(in MixerCommand command)
    {
        _waited++;
        MixerCommandKind kind = command.Kind;
        for (int index = 0; index < _waitingCount; index++)
        {
            ref MixerCommand other = ref _waiting[index];
            if (other.Kind != kind)
            {
                continue;
            }

            bool voices = kind == MixerCommandKind.Stop || kind == MixerCommandKind.StopAt;
            bool buses = kind == MixerCommandKind.SetBus || kind == MixerCommandKind.PauseBus;
            if ((voices && other.Slot != command.Slot) || (buses && other.Bus != command.Bus))
            {
                continue;
            }

            // The same setting again: the later one stands, at the end of the line, as it was sent last.
            int after = _waitingCount - index - 1;
            Array.Copy(_waiting, index + 1, _waiting, index, after);
            _waitingCount--;
            break;
        }

        if (_waitingCount == _waiting.Length)
        {
            Array.Resize(ref _waiting, _waiting.Length * 2);
        }

        _waiting[_waitingCount] = command;
        _waitingCount++;
    }

    /// <summary>Sends the commands that waited, in their order, as far as the queue has room.</summary>
    private void SendWaiting()
    {
        int sent = 0;
        while (sent < _waitingCount && _mixer.Commands.TryAdd(in _waiting[sent]))
        {
            sent++;
        }

        if (sent == 0)
        {
            return;
        }

        int left = _waitingCount - sent;
        Array.Copy(_waiting, sent, _waiting, 0, left);
        Array.Clear(_waiting, left, sent);
        _waitingCount = left;
    }

    private void SendBus(AudioBusType bus)
    {
        float volume = Settings.GetVolume(bus);
        if (bus == AudioBusType.Master && _muted)
        {
            volume = 0;
        }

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

    /// <summary>Tells once of calls refused for what they were given, until a frame passes without one.</summary>
    private void TellOdd()
    {
        if (_odd == 0)
        {
            _oddTold = false;
            return;
        }

        if (!_oddTold)
        {
            string message = string.Format(CultureInfo.InvariantCulture, "{0} sound calls were refused; the first was {1}.", _odd, _oddCall);
            _log.Write(LogLevel.Warning, message);
            _oddTold = true;
        }

        _odd = 0;
    }

    /// <summary>Tells once of blocks the mixer silenced, until a frame passes without one.</summary>
    private void TellCleared(int cleared)
    {
        if (cleared == 0)
        {
            _clearedTold = false;
            return;
        }

        if (!_clearedTold)
        {
            string message = string.Format(CultureInfo.InvariantCulture, "The mix held a sample that is not finite in {0} blocks: each was silenced, and the reverb, the filters and the limiter started again from silence.", cleared);
            _log.Write(LogLevel.Error, message);
            _clearedTold = true;
        }
    }

    /// <summary>Tells once of buffers the mixer threw in, with its first exception, until a frame passes without one.</summary>
    private void TellMixerFailed(Exception? failure, int count)
    {
        if (failure == null)
        {
            _mixerFailureTold = false;
            return;
        }

        if (!_mixerFailureTold)
        {
            string message = string.Format(CultureInfo.InvariantCulture, "The mixer failed while filling {0} of the device's buffers, which played silent instead. Its first failure follows.", count);
            _log.Write(LogLevel.Error, message, failure);
            _mixerFailureTold = true;
        }
    }

    /// <summary>Warns once of callbacks that came too late, until a frame passes without a new one.</summary>
    private void TellLate(long lateEver)
    {
        long late = lateEver - _lateSeen;
        _lateSeen = lateEver;
        if (late == 0)
        {
            _lateTold = false;
            return;
        }

        if (!_lateTold)
        {
            string message = string.Format(CultureInfo.InvariantCulture, "The sound device asked for sound too late {0} times since the last frame ({1} since it opened); what it had queued may have run out, which is heard as a crackle.", late, lateEver);
            _log.Write(LogLevel.Warning, message);
            _lateTold = true;
        }
    }

    /// <summary>Tells once of commands lost to a full queue, until a frame passes without one.</summary>
    private void TellDropped()
    {
        if (_dropped == 0 && _waited == 0)
        {
            _droppedTold = false;
            return;
        }

        if (!_droppedTold)
        {
            string message = string.Format(
                CultureInfo.InvariantCulture,
                "The sound thread took none of {0} sound commands, so the queue was full: {1} voices to start were let go, and {2} commands wait and are sent again each frame (of a voice's volumes, direction and pitch, only the latest).",
                Mixer.CommandCapacity,
                _dropped,
                _waited);
            _log.Write(LogLevel.Warning, message);
            _droppedTold = true;
        }

        _dropped = 0;
        _waited = 0;
    }
}
