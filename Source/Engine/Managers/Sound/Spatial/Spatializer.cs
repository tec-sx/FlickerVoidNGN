using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

using Microsoft.Extensions.Logging;

using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Memory;

namespace Straylight.Engine.Managers.Sound.Spatial;

/// <summary>
/// Gives 3D voices their direction: head-related through Valve's Steam Audio where its library is present (heard in front, behind,
/// above), left and right by an equal-power pan where it is not. Which one is decided once, at the start. Every voice slot has its
/// binaural effect from the start, so a 3D voice costs no creation when it plays. Steam Audio's memory is counted under the Sound
/// tag. Used on the sound thread only, after the start.
/// </summary>
internal sealed unsafe class Spatializer : IDisposable
{
    /// <summary>The frames Steam Audio processes at a time: the mixer's block.</summary>
    public const int FrameSize = AudioFormat.BlockFrames;

    /// <summary>How far to a side the pan can go, so a panned voice is never heard in one ear alone.</summary>
    public const float PanWidth = 0.8f;

    public readonly bool HeadRelated;

    /// <summary>The bytes before each block Steam Audio is given: the buffer it lies in and the Memory Manager that counts it.</summary>
    private const int BlockHeader = 64;

    /// <summary>The Memory Manager counting what Steam Audio allocates on this thread while the spatializer opens it; 0 counts nowhere.</summary>
    [ThreadStatic]
    private static nint t_counting;

    private readonly nint[] _effects = new nint[SoundManager.MaxVoices];
    private readonly float[] _x = new float[SoundManager.MaxVoices];
    private readonly float[] _y = new float[SoundManager.MaxVoices];
    private readonly float[] _z = new float[SoundManager.MaxVoices];
    private readonly float[] _gain = new float[SoundManager.MaxVoices];

    /// <summary>The gains to each ear the last block ended on, which the next one ramps from.</summary>
    private readonly float[] _heardLeft = new float[SoundManager.MaxVoices];
    private readonly float[] _heardRight = new float[SoundManager.MaxVoices];

    /// <summary>Whether a slot has had no block since its voice started, so its first block takes its gains at once.</summary>
    private readonly bool[] _fresh = new bool[SoundManager.MaxVoices];
    private readonly float[] _left = new float[FrameSize];
    private readonly float[] _right = new float[FrameSize];
    private nint _context;
    private nint _hrtf;
    private GCHandle _memory;

    public Spatializer(bool headRelated, MemoryManager memory, LogCategory log)
    {
        for (int slot = 0; slot < SoundManager.MaxVoices; slot++)
        {
            Reset(slot);
        }

        if (!headRelated)
        {
            log.Write(LogLevel.Information, "3D sound is panned left and right, as the options ask.");
            return;
        }

        _memory = GCHandle.Alloc(memory);
        string? problem = TryOpenSteamAudio();
        if (problem != null)
        {
            ReleaseSteamAudio();
            log.Write(LogLevel.Information, problem);
            return;
        }

        HeadRelated = true;
        log.Write(LogLevel.Information, "3D sound is head-related, through Steam Audio.");
    }

    /// <summary>Readies a slot for a new voice: straight ahead at full gain, with nothing of the last voice left in its effect.</summary>
    public void Reset(int slot)
    {
        _x[slot] = 0;
        _y[slot] = 0;
        _z[slot] = -1;
        _gain[slot] = 1;
        _fresh[slot] = true;
        nint effect = _effects[slot];
        if (effect != 0)
        {
            SteamAudioNative.iplBinauralEffectReset(effect);
        }
    }

    /// <summary>Empties a playing voice's effect of what it heard, keeping its direction and gain.</summary>
    public void Forget(int slot)
    {
        nint effect = _effects[slot];
        if (effect != 0)
        {
            SteamAudioNative.iplBinauralEffectReset(effect);
        }
    }

    /// <summary>Where a voice is heard from, in the listener's axes (x right, y up, z behind, so -z is ahead), and its gain.</summary>
    public void SetDirection(int slot, float x, float y, float z, float gain)
    {
        float length = MathF.Sqrt((x * x) + (y * y) + (z * z));
        if (length < 1e-6f)
        {
            _x[slot] = 0;
            _y[slot] = 0;
            _z[slot] = -1;
        }
        else
        {
            _x[slot] = x / length;
            _y[slot] = y / length;
            _z[slot] = z / length;
        }

        _gain[slot] = gain;
    }

    /// <summary>Hears a block of mono, a whole block, from the slot's direction, into interleaved stereo; gains ramp across the block.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public void Apply(int slot, ReadOnlySpan<float> mono, Span<float> stereo)
    {
        float gain = _gain[slot];
        float targetLeft;
        float targetRight;
        if (HeadRelated)
        {
            Binaural(slot, mono);
            targetLeft = gain;
            targetRight = gain;
        }
        else
        {
            float angle = ((_x[slot] * PanWidth) + 1) * MathF.PI / 4;
            targetLeft = MathF.Cos(angle) * gain;
            targetRight = MathF.Sin(angle) * gain;
        }

        float left = _heardLeft[slot];
        float right = _heardRight[slot];
        if (_fresh[slot])
        {
            left = targetLeft;
            right = targetRight;
            _fresh[slot] = false;
        }

        float leftStep = (targetLeft - left) / FrameSize;
        float rightStep = (targetRight - right) / FrameSize;
        if (HeadRelated)
        {
            for (int frame = 0; frame < FrameSize; frame++)
            {
                left += leftStep;
                right += rightStep;
                stereo[frame * 2] = _left[frame] * left;
                stereo[(frame * 2) + 1] = _right[frame] * right;
            }
        }
        else
        {
            for (int frame = 0; frame < FrameSize; frame++)
            {
                left += leftStep;
                right += rightStep;
                float sample = mono[frame];
                stereo[frame * 2] = sample * left;
                stereo[(frame * 2) + 1] = sample * right;
            }
        }

        _heardLeft[slot] = targetLeft;
        _heardRight[slot] = targetRight;
    }

    public void Dispose()
    {
        ReleaseSteamAudio();
        if (_memory.IsAllocated)
        {
            _memory.Free();
        }
    }

    /// <summary>Runs Steam Audio's binaural effect for the slot's direction over the block into the left and right scratch rows.</summary>
    private void Binaural(int slot, ReadOnlySpan<float> mono)
    {
        SteamAudioNative.BinauralEffectParams parameters = new SteamAudioNative.BinauralEffectParams();
        parameters.X = _x[slot];
        parameters.Y = _y[slot];
        parameters.Z = _z[slot];
        parameters.Interpolation = SteamAudioNative.InterpolationBilinear;
        parameters.SpatialBlend = 1;
        parameters.Hrtf = _hrtf;
        fixed (float* input = mono)
        fixed (float* left = _left)
        fixed (float* right = _right)
        {
            float* inputChannel = input;
            float** outputChannels = stackalloc float*[2];
            outputChannels[0] = left;
            outputChannels[1] = right;
            SteamAudioNative.AudioBuffer inputBuffer = new SteamAudioNative.AudioBuffer();
            inputBuffer.Channels = 1;
            inputBuffer.Samples = FrameSize;
            inputBuffer.Data = &inputChannel;
            SteamAudioNative.AudioBuffer outputBuffer = new SteamAudioNative.AudioBuffer();
            outputBuffer.Channels = 2;
            outputBuffer.Samples = FrameSize;
            outputBuffer.Data = outputChannels;
            SteamAudioNative.iplBinauralEffectApply(_effects[slot], &parameters, &inputBuffer, &outputBuffer);
        }
    }

    /// <summary>Opens Steam Audio's context, its default HRTF and an effect for every slot; the reason it could not, or null.</summary>
    private string? TryOpenSteamAudio()
    {
        SteamAudioNative.Register();
        t_counting = GCHandle.ToIntPtr(_memory);
        try
        {
            SteamAudioNative.ContextSettings settings = new SteamAudioNative.ContextSettings();
            settings.Version = SteamAudioNative.Version;
            settings.SimdLevel = SteamAudioNative.SimdAvx2;
            settings.AllocateCallback = (nint)(delegate* unmanaged[Cdecl]<nuint, nuint, void*>)&Allocate;
            settings.FreeCallback = (nint)(delegate* unmanaged[Cdecl]<void*, void>)&Free;
            nint context = 0;
            if (SteamAudioNative.iplContextCreate(&settings, &context) != 0)
            {
                return "Steam Audio refused to start, so 3D sound is panned left and right.";
            }

            _context = context;
            SteamAudioNative.AudioSettings audio = new SteamAudioNative.AudioSettings();
            audio.SamplingRate = AudioFormat.SampleRate;
            audio.FrameSize = FrameSize;
            SteamAudioNative.HrtfSettings hrtfSettings = new SteamAudioNative.HrtfSettings();
            hrtfSettings.Volume = 1;
            nint hrtf = 0;
            if (SteamAudioNative.iplHRTFCreate(context, &audio, &hrtfSettings, &hrtf) != 0)
            {
                return "Steam Audio could not make its HRTF, so 3D sound is panned left and right.";
            }

            _hrtf = hrtf;
            SteamAudioNative.BinauralEffectSettings effectSettings = new SteamAudioNative.BinauralEffectSettings();
            effectSettings.Hrtf = hrtf;
            for (int slot = 0; slot < _effects.Length; slot++)
            {
                nint effect = 0;
                if (SteamAudioNative.iplBinauralEffectCreate(context, &audio, &effectSettings, &effect) != 0)
                {
                    return "Steam Audio could not make a binaural effect, so 3D sound is panned left and right.";
                }

                _effects[slot] = effect;
            }

            return null;
        }
        catch (DllNotFoundException)
        {
            return "Steam Audio's library is not here, so 3D sound is panned left and right.";
        }
        catch (EntryPointNotFoundException)
        {
            return "Steam Audio's library is not the version the engine was written for, so 3D sound is panned left and right.";
        }
        catch (BadImageFormatException)
        {
            return "Steam Audio's library is not for this machine, so 3D sound is panned left and right.";
        }
        finally
        {
            t_counting = 0;
        }
    }

    /// <summary>Steam Audio's allocation: from the Memory Manager opening it on this thread, else uncounted; null for an alignment past 64.</summary>
    [UnmanagedCallersOnly(CallConvs = new Type[] { typeof(CallConvCdecl) })]
    private static void* Allocate(nuint size, nuint alignment)
    {
        if (alignment > BlockHeader || size > int.MaxValue - BlockHeader)
        {
            return null;
        }

        nint counting = t_counting;
        byte* block;
        if (counting != 0)
        {
            GCHandle handle = GCHandle.FromIntPtr(counting);
            MemoryManager memory = (MemoryManager)handle.Target!;
            NativeBuffer<byte> buffer = memory.AllocateUncleared<byte>((int)size + BlockHeader, MemoryTagType.Sound);
            block = buffer.Pointer;
            *(NativeBuffer<byte>*)block = buffer;
        }
        else
        {
            block = (byte*)NativeMemory.AlignedAlloc(size + BlockHeader, BlockHeader);
        }

        *(nint*)(block + sizeof(NativeBuffer<byte>)) = counting;
        return block + BlockHeader;
    }

    [UnmanagedCallersOnly(CallConvs = new Type[] { typeof(CallConvCdecl) })]
    private static void Free(void* pointer)
    {
        if (pointer == null)
        {
            return;
        }

        byte* block = (byte*)pointer - BlockHeader;
        nint counting = *(nint*)(block + sizeof(NativeBuffer<byte>));
        if (counting == 0)
        {
            NativeMemory.AlignedFree(block);
            return;
        }

        NativeBuffer<byte> buffer = *(NativeBuffer<byte>*)block;
        GCHandle owner = GCHandle.FromIntPtr(counting);
        MemoryManager memory = (MemoryManager)owner.Target!;
        memory.Free(ref buffer);
    }

    private void ReleaseSteamAudio()
    {
        for (int slot = 0; slot < _effects.Length; slot++)
        {
            nint effect = _effects[slot];
            if (effect != 0)
            {
                SteamAudioNative.iplBinauralEffectRelease(&effect);
                _effects[slot] = 0;
            }
        }

        if (_hrtf != 0)
        {
            nint hrtf = _hrtf;
            SteamAudioNative.iplHRTFRelease(&hrtf);
            _hrtf = 0;
        }

        if (_context != 0)
        {
            nint context = _context;
            SteamAudioNative.iplContextRelease(&context);
            _context = 0;
        }
    }
}
