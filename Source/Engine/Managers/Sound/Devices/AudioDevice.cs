using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;

using Silk.NET.SDL;

using Straylight.Engine.Managers.Sound.Mixing;
using Straylight.Engine.Services.Common;

namespace Straylight.Engine.Managers.Sound.Devices;

/// <summary>
/// An output device through SDL, the system's own or one named. SDL's sound thread calls a static function of ours through a function pointer, handing it
/// this device; the function has the mixer fill SDL's buffer and times it.
/// </summary>
internal sealed unsafe class AudioDevice : IDisposable
{
    /// <summary>SDL's AUDIO_F32LSB: 32-bit floats, little-endian.</summary>
    private const ushort FloatSamples = 0x8120;

    private const string AudioDriverHint = "SDL_AUDIODRIVER";

    /// <summary>The frames SDL asks the mixer for at a time.</summary>
    public readonly int BufferFrames;

    /// <summary>SDL's name for the driver that plays it, such as <c>pulseaudio</c>, <c>wasapi</c> or <c>dummy</c>.</summary>
    public readonly string Driver;

    private readonly Sdl _sdl;
    private readonly Mixer _mixer;
    private readonly AudioTiming _timing;
    private uint _device;
    private GCHandle _self;
    private Exception? _failure;
    private int _failures;

    private AudioDevice(Sdl sdl, Mixer mixer, int bufferFrames, string driver)
    {
        _sdl = sdl;
        _mixer = mixer;
        BufferFrames = bufferFrames;
        Driver = driver;
        _timing = new AudioTiming(bufferFrames);
    }

    /// <summary>
    /// Opens the output device of that name, or the system's own for an empty one, and starts it pulling the mixer; null, with the
    /// reason, where it does not open, as on a build server. <paramref name="driver"/> names SDL's driver in place of the system's.
    /// </summary>
    public static AudioDevice? TryOpen(Mixer mixer, int bufferFrames, string? driver, string name, out string problem)
    {
        problem = string.Empty;
        NativeLibraryPaths.AddRuntimesFolder();
        Sdl sdl;
        try
        {
            sdl = Sdl.GetApi();
        }
        catch (DllNotFoundException exception)
        {
            problem = exception.Message;
            return null;
        }
        catch (FileNotFoundException exception)
        {
            problem = exception.Message;
            return null;
        }

        if (!InitAudio(sdl, driver, out problem))
        {
            return null;
        }

        AudioSpec wanted = new AudioSpec();
        wanted.Freq = AudioFormat.SampleRate;
        wanted.Format = FloatSamples;
        wanted.Channels = AudioFormat.Channels;
        wanted.Samples = (ushort)bufferFrames;
        wanted.Callback = new PfnAudioCallback(&Fill);
        AudioSpec got = new AudioSpec();
        string driverName = sdl.GetCurrentAudioDriverS();
        AudioDevice device = new AudioDevice(sdl, mixer, bufferFrames, driverName);
        device._self = GCHandle.Alloc(device);
        wanted.Userdata = (void*)GCHandle.ToIntPtr(device._self);
        uint opened;
        if (name.Length == 0)
        {
            opened = sdl.OpenAudioDevice((byte*)null, 0, &wanted, &got, 0);
        }
        else
        {
            opened = sdl.OpenAudioDevice(name, 0, &wanted, &got, 0);
        }

        if (opened == 0)
        {
            problem = ReadError(sdl);
            device._self.Free();
            sdl.QuitSubSystem(Sdl.InitAudio);
            return null;
        }

        device._device = opened;
        sdl.PauseAudioDevice(opened, 0);
        return device;
    }

    /// <summary>The names of the output devices SDL's driver knows now.</summary>
    public string[] GetNames()
    {
        int count = Math.Max(_sdl.GetNumAudioDevices(0), 0);
        string[] names = new string[count];
        for (int index = 0; index < count; index++)
        {
            byte* name = _sdl.GetAudioDeviceName(index, 0);
            names[index] = Marshal.PtrToStringUTF8((nint)name) ?? "";
        }

        return names;
    }

    /// <summary>How the sound thread has kept up since this was last asked: late callbacks, the longest wait and the mixer's load.</summary>
    public AudioTimingReport TakeTiming()
    {
        return _timing.Take();
    }

    /// <summary>The callbacks that came too late since the device opened; see <see cref="AudioTimingReport.Late"/>.</summary>
    public long LateCallbacks
    {
        get
        {
            return _timing.LateEver;
        }
    }

    /// <summary>The first exception the mixer threw since the last take, or null, and how many callbacks it threw in; each played silent.</summary>
    public Exception? TakeFailure(out int count)
    {
        count = Interlocked.Exchange(ref _failures, 0);
        return Interlocked.Exchange(ref _failure, null);
    }

    /// <summary>Stops the device; SDL waits for a callback in progress, so the mixer is the main thread's again afterwards.</summary>
    public void Dispose()
    {
        if (_device == 0)
        {
            return;
        }

        _sdl.CloseAudioDevice(_device);
        _device = 0;
        _sdl.QuitSubSystem(Sdl.InitAudio);
        _self.Free();
    }

    // SDL's texts are UTF-8; Silk.NET's own readers take them for the system's code page on Windows.
    private static string ReadError(Sdl sdl)
    {
        byte* error = sdl.GetError();
        return Marshal.PtrToStringUTF8((nint)error) ?? "";
    }

    /// <summary>Starts SDL's sound on the driver asked for, putting back whatever driver the hint named before.</summary>
    private static bool InitAudio(Sdl sdl, string? driver, out string problem)
    {
        problem = string.Empty;
        string? before = null;
        if (driver != null)
        {
            before = sdl.GetHintS(AudioDriverHint);
            sdl.SetHint(AudioDriverHint, driver);
        }

        int result = sdl.InitSubSystem(Sdl.InitAudio);
        if (driver != null)
        {
            sdl.SetHint(AudioDriverHint, before);
        }

        if (result != 0)
        {
            problem = ReadError(sdl);
            return false;
        }

        return true;
    }

    [UnmanagedCallersOnly(CallConvs = new Type[] { typeof(CallConvCdecl) })]
    private static void Fill(void* userdata, byte* stream, int length)
    {
        Span<float> output = new Span<float>(stream, length / sizeof(float));
        GCHandle handle = GCHandle.FromIntPtr((nint)userdata);
        AudioDevice device = Unsafe.As<AudioDevice>(handle.Target!);
        AudioTiming timing = device._timing;
        long started = timing.Begin();
        try
        {
            device._mixer.Render(output);
        }
        catch (Exception exception)
        {
            // An exception may not cross into SDL's thread; the buffer plays silent instead, and the main thread is told.
            output.Clear();
            Interlocked.CompareExchange(ref device._failure, exception, null);
            Interlocked.Increment(ref device._failures);
        }

        timing.End(started, output.Length / AudioFormat.Channels);
    }
}
