using System.Collections.Concurrent;
using System.Numerics;
using System.Runtime.InteropServices;

using FlickerVoid.EngineLegacy.Audio.Mixing.Effects;

namespace FlickerVoid.EngineLegacy.Audio.Mixing;

/// <summary>
/// Mixes voices into buses and the buses into one stereo output, counting the frames it has rendered, the clock everything is
/// scheduled on. The game thread sends commands and takes the voices that ended; a device's audio thread calls
/// <see cref="Render"/>, which neither allocates nor locks.
/// </summary>
public sealed class Mixer
{
    public const int MaxVoices = 64;

    private const float CutoffFollow = 0.1f;
    private const float WetFollow = 0.02f;
    private const float CutoffSnap = 50;

    private static readonly int BusCount = Enum.GetValues<AudioBusType>().Length;

    private readonly ConcurrentQueue<MixerCommand> _commands = new();
    private readonly ConcurrentQueue<int> _finished = new();

    /// <summary>The voices that ended in the block being rendered, told only once its frames are counted in <see cref="Position"/>.</summary>
    private readonly List<int> _ended = new(MaxVoices * 4);
    private readonly Voice[] _voices = new Voice[MaxVoices];
    private readonly Bus[] _buses = new Bus[BusCount];
    private readonly float[] _scratch = new float[AudioFormat.BlockFrames * AudioFormat.Channels];
    private readonly float[] _send = new float[AudioFormat.BlockFrames * AudioFormat.Channels];
    private readonly Reverb _reverb = new();
    private readonly Limiter _limiter = new();
    private float _wet;
    private float _targetWet;
    private long _position;

    public Mixer()
    {
        for (int index = 0; index < _voices.Length; index++)
        {
            _voices[index] = new Voice();
        }

        for (int index = 0; index < _buses.Length; index++)
        {
            _buses[index] = new Bus();
        }
    }

    /// <summary>The frames rendered so far.</summary>
    public long Position => Interlocked.Read(ref _position);

    public void Send(in MixerCommand command) => _commands.Enqueue(command);

    /// <summary>The loudest sample a voice put out since this was last asked, 0 to 1; 0 for a voice that is not playing.</summary>
    public float TakeVoicePeak(int voice)
    {
        foreach (Voice candidate in _voices)
        {
            if (candidate.Active && candidate.Id == voice)
            {
                float peak = candidate.Peak;
                candidate.Peak = 0;
                return peak;
            }
        }

        return 0;
    }

    /// <summary>The loudest sample a bus put out, after its gain, since this was last asked.</summary>
    public float TakeBusPeak(AudioBusType bus)
    {
        Bus found = _buses[(int)bus];
        float peak = found.Peak;
        found.Peak = 0;
        return peak;
    }

    /// <summary>The lowest gain the master's limiter turned the mix down to since this was last asked; 1 when it never had to.</summary>
    public float TakeLimit() => _limiter.TakeLowest();

    /// <summary>Takes the id of a voice that ended (its source ran out, it was stopped, or no voice was free for it) since the last call.</summary>
    public bool TryTakeFinished(out int voice) => _finished.TryDequeue(out voice);

    /// <summary>Renders the next frames of interleaved stereo into <paramref name="output"/>.</summary>
    public void Render(Span<float> output)
    {
        int blockSamples = AudioFormat.BlockFrames * AudioFormat.Channels;
        while (output.Length > 0)
        {
            int samples = Math.Min(output.Length, blockSamples);
            RenderBlock(output[..samples]);
            output = output[samples..];
        }
    }

    private static float Follow(float cutoff, float target)
    {
        float difference = target - cutoff;
        if (MathF.Abs(difference) <= CutoffSnap)
        {
            return target;
        }

        return cutoff + (difference * CutoffFollow);
    }

    private void RenderBlock(Span<float> output)
    {
        TakeCommands();
        int frames = output.Length / AudioFormat.Channels;
        foreach (Bus bus in _buses)
        {
            Array.Clear(bus.Buffer, 0, output.Length);
        }

        foreach (Voice voice in _voices)
        {
            if (voice.Active)
            {
                MixVoice(voice, frames);
            }
        }

        Bus master = _buses[(int)AudioBusType.Master];
        Span<float> mix = master.Buffer.AsSpan(0, output.Length);
        Span<float> send = _send.AsSpan(0, output.Length);
        send.Clear();
        for (int index = 1; index < _buses.Length; index++)
        {
            Bus bus = _buses[index];
            Span<float> buffer = bus.Buffer.AsSpan(0, output.Length);
            bool rings = (AudioBusType)index is AudioBusType.Ambience or AudioBusType.Effects or AudioBusType.Dialogue;
            MixBus(bus, buffer, mix, rings ? send : default);
        }

        _wet += (_targetWet - _wet) * WetFollow;
        if (_wet > 0.0001f || _targetWet > 0)
        {
            _reverb.Process(send, mix, _wet);
        }

        master.Buffer.AsSpan(0, output.Length).CopyTo(_scratch);
        Span<float> whole = _scratch.AsSpan(0, output.Length);
        output.Clear();
        MixBus(master, whole, output);
        _limiter.Process(output);

        Interlocked.Add(ref _position, frames);
        foreach (int ended in _ended)
        {
            _finished.Enqueue(ended);
        }

        _ended.Clear();
    }

    /// <summary>Filters a bus's block, and adds it to <paramref name="into"/> at its gain, ramped across the block.</summary>
    private static void MixBus(Bus bus, Span<float> buffer, Span<float> into, Span<float> send = default)
    {
        bus.Cutoff = Follow(bus.Cutoff, bus.TargetCutoff);
        bus.Filter.Process(buffer, bus.Cutoff);
        int frames = buffer.Length / AudioFormat.Channels;
        float step = frames == 0 ? 0 : (bus.TargetGain - bus.Gain) / frames;
        float gain = bus.Gain;
        float peak = bus.Peak;
        if (step == 0)
        {
            Vector<float> gains = new(gain);
            bus.Peak = MixSteady(buffer, gains, into, send, peak);
            return;
        }

        for (int frame = 0; frame < frames; frame++)
        {
            gain += step;
            float left = buffer[frame * 2] * gain;
            float right = buffer[(frame * 2) + 1] * gain;
            peak = MathF.Max(peak, MathF.Max(MathF.Abs(left), MathF.Abs(right)));
            into[frame * 2] += left;
            into[(frame * 2) + 1] += right;
            if (!send.IsEmpty)
            {
                send[frame * 2] += left;
                send[(frame * 2) + 1] += right;
            }
        }

        bus.Gain = bus.TargetGain;
        bus.Peak = peak;
    }

    private void MixVoice(Voice voice, int frames)
    {
        Bus bus = _buses[(int)voice.Bus];
        if (bus.Paused)
        {
            return;
        }

        long wait = voice.Start - _position;
        if (wait >= frames)
        {
            return;
        }

        int offset = wait > 0 ? (int)wait : 0;
        int wanted = frames - offset;
        Span<float> block = _scratch.AsSpan(0, wanted * AudioFormat.Channels);
        int read = voice.Source!.Read(block);
        Span<float> played = block[..(read * AudioFormat.Channels)];
        voice.Cutoff = Follow(voice.Cutoff, voice.TargetCutoff);
        voice.Filter.Process(played, voice.Cutoff);
        Span<float> into = bus.Buffer.AsSpan(offset * AudioFormat.Channels);
        float leftStep = (voice.TargetLeft - voice.Left) / wanted;
        float rightStep = (voice.TargetRight - voice.Right) / wanted;
        bool faded = false;
        float peak = voice.Peak;
        long first = _position + offset;
        if (IsSteady(voice, leftStep, rightStep, first + read))
        {
            Vector<float> gains = EarGains(voice.Left, voice.Right);
            voice.Peak = MixSteady(played, gains, into, default, peak);
            if (read < wanted)
            {
                End(voice);
            }

            return;
        }

        for (int frame = 0; frame < read; frame++)
        {
            voice.Left += leftStep;
            voice.Right += rightStep;
            if (voice.StopAt >= 0 && voice.FadeTotal == 0 && first + frame >= voice.StopAt)
            {
                if (voice.StopFade <= 0)
                {
                    faded = true;
                    break;
                }

                voice.FadeTotal = voice.StopFade;
                voice.FadeLeft = voice.StopFade;
            }

            float fade = 1;
            if (voice.FadeTotal > 0)
            {
                fade = voice.FadeLeft / (float)voice.FadeTotal;
                voice.FadeLeft--;
                if (voice.FadeLeft <= 0)
                {
                    faded = true;
                    break;
                }
            }

            if (voice.FadeInDone < voice.FadeInTotal)
            {
                fade *= voice.FadeInDone / (float)voice.FadeInTotal;
                voice.FadeInDone++;
            }

            float heardLeft = played[frame * 2] * voice.Left * fade;
            float heardRight = played[(frame * 2) + 1] * voice.Right * fade;
            peak = MathF.Max(peak, MathF.Max(MathF.Abs(heardLeft), MathF.Abs(heardRight)));
            into[frame * 2] += heardLeft;
            into[(frame * 2) + 1] += heardRight;
        }

        voice.Peak = peak;

        voice.Left = voice.TargetLeft;
        voice.Right = voice.TargetRight;
        if (faded || read < wanted)
        {
            End(voice);
        }
    }

    /// <summary>Whether a voice keeps its gains, fades and stop through the frames before <paramref name="end"/>.</summary>
    private static bool IsSteady(Voice voice, float leftStep, float rightStep, long end)
    {
        if (leftStep != 0 || rightStep != 0 || voice.FadeTotal > 0 || voice.FadeInDone < voice.FadeInTotal)
        {
            return false;
        }

        return voice.StopAt < 0 || voice.StopAt >= end;
    }

    /// <summary>A vector of interleaved left and right gains, as stereo samples line up in it.</summary>
    private static Vector<float> EarGains(float left, float right)
    {
        Span<float> gains = stackalloc float[Vector<float>.Count];
        for (int index = 0; index < gains.Length; index += 2)
        {
            gains[index] = left;
            gains[index + 1] = right;
        }

        return new Vector<float>(gains);
    }

    /// <summary>
    /// Adds the samples at their gains (interleaved, starting on a left one) to <paramref name="into"/> and the send when there is
    /// one, and returns the peak grown by the loudest of them; the same sums as frame by frame, a vector at a time.
    /// </summary>
    private static float MixSteady(ReadOnlySpan<float> samples, Vector<float> gains, Span<float> into, Span<float> send, float peak)
    {
        int width = Vector<float>.Count;
        int whole = samples.Length - (samples.Length % width);
        ReadOnlySpan<Vector<float>> sampleVectors = MemoryMarshal.Cast<float, Vector<float>>(samples[..whole]);
        Span<Vector<float>> intoVectors = MemoryMarshal.Cast<float, Vector<float>>(into[..whole]);
        Span<Vector<float>> sendVectors = default;
        if (!send.IsEmpty)
        {
            sendVectors = MemoryMarshal.Cast<float, Vector<float>>(send[..whole]);
        }

        Vector<float> loudest = Vector<float>.Zero;
        for (int index = 0; index < sampleVectors.Length; index++)
        {
            Vector<float> heard = sampleVectors[index] * gains;
            Vector<float> size = Vector.Abs(heard);
            loudest = Vector.Max(loudest, size);
            intoVectors[index] += heard;
            if (!send.IsEmpty)
            {
                sendVectors[index] += heard;
            }
        }

        for (int index = 0; index < width; index++)
        {
            peak = MathF.Max(peak, loudest[index]);
        }

        for (int index = whole; index < samples.Length; index++)
        {
            float heard = samples[index] * gains[index % width];
            peak = MathF.Max(peak, MathF.Abs(heard));
            into[index] += heard;
            if (!send.IsEmpty)
            {
                send[index] += heard;
            }
        }

        return peak;
    }

    private void TakeCommands()
    {
        while (_commands.TryDequeue(out MixerCommand command))
        {
            switch (command.Kind)
            {
                case MixerCommandKind.Play:
                    Play(in command);
                    break;
                case MixerCommandKind.SetVoice:
                    if (Find(command.Voice) is { } set)
                    {
                        set.TargetLeft = command.Left;
                        set.TargetRight = command.Right;
                        set.TargetCutoff = command.Cutoff;
                    }

                    break;
                case MixerCommandKind.Stop:
                    Stop(in command);
                    break;
                case MixerCommandKind.StopAt:
                    StopAt(in command);
                    break;
                case MixerCommandKind.SetBus:
                    Bus bus = _buses[(int)command.Bus];
                    bus.TargetGain = command.Left;
                    bus.TargetCutoff = command.Cutoff;
                    break;
                case MixerCommandKind.SetReverb:
                    _targetWet = command.Left;
                    _reverb.Size = command.Size;
                    _reverb.Damping = command.Right;
                    break;
                case MixerCommandKind.SetLimiter:
                    _limiter.InputGain = command.Left;
                    _limiter.Ceiling = command.Right;
                    break;
                case MixerCommandKind.PauseBus:
                    _buses[(int)command.Bus].Paused = command.Paused;
                    break;
            }
        }
    }

    private void Play(in MixerCommand command)
    {
        Voice? free = null;
        foreach (Voice voice in _voices)
        {
            if (!voice.Active)
            {
                free = voice;
                break;
            }
        }

        if (free is null || command.Source is null)
        {
            _ended.Add(command.Voice);
            return;
        }

        free.Active = true;
        free.Peak = 0;
        free.Id = command.Voice;
        free.Source = command.Source;
        free.Bus = command.Bus;
        free.Left = command.Left;
        free.Right = command.Right;
        free.TargetLeft = command.Left;
        free.TargetRight = command.Right;
        free.Cutoff = command.Cutoff;
        free.TargetCutoff = command.Cutoff;
        free.Filter = default;
        free.Start = command.Frames;
        free.FadeLeft = 0;
        free.FadeTotal = 0;
        free.FadeInTotal = command.More;
        free.FadeInDone = 0;
        free.StopAt = -1;
        free.StopFade = 0;
        if (command.CatchUp)
        {
            CatchUp(free);
        }
    }

    /// <summary>Reads past what a voice scheduled on a frame that has passed would have played by now.</summary>
    private void CatchUp(Voice voice)
    {
        long missed = _position - voice.Start;
        while (missed > 0)
        {
            long most = Math.Min(missed, AudioFormat.BlockFrames);
            int frames = (int)most;
            Span<float> skipped = _scratch.AsSpan(0, frames * AudioFormat.Channels);
            int read = voice.Source!.Read(skipped);
            if (read < frames)
            {
                End(voice);
                return;
            }

            missed -= frames;
        }
    }

    private void StopAt(in MixerCommand command)
    {
        Voice? voice = Find(command.Voice);
        if (voice is null)
        {
            return;
        }

        if (command.More <= voice.Start)
        {
            End(voice);
            return;
        }

        voice.StopAt = command.More;
        voice.StopFade = command.Frames;
    }

    private void Stop(in MixerCommand command)
    {
        Voice? voice = Find(command.Voice);
        if (voice is null)
        {
            return;
        }

        if (command.Frames <= 0 || voice.Start > _position)
        {
            End(voice);
            return;
        }

        if (voice.FadeTotal == 0)
        {
            voice.FadeTotal = command.Frames;
            voice.FadeLeft = command.Frames;
        }
    }

    private Voice? Find(int id)
    {
        foreach (Voice voice in _voices)
        {
            if (voice.Active && voice.Id == id)
            {
                return voice;
            }
        }

        return null;
    }

    private void End(Voice voice)
    {
        voice.Active = false;
        voice.Source = null;
        _ended.Add(voice.Id);
    }

    private sealed class Voice
    {
        public bool Active;
        public int Id;
        public ISoundSource? Source;
        public AudioBusType Bus;
        public float Left;
        public float Right;
        public float TargetLeft;
        public float TargetRight;
        public float Cutoff;
        public float TargetCutoff;
        public LowPass Filter;
        public long Start;
        public long FadeLeft;
        public long FadeTotal;
        public long FadeInTotal;
        public long FadeInDone;
        public long StopAt = -1;
        public long StopFade;
        public float Peak;
    }

    private sealed class Bus
    {
        public readonly float[] Buffer = new float[AudioFormat.BlockFrames * AudioFormat.Channels];
        public float Gain = 1;
        public float TargetGain = 1;
        public float Cutoff = MixerCommand.NoCutoff;
        public float TargetCutoff = MixerCommand.NoCutoff;
        public LowPass Filter;
        public bool Paused;
        public float Peak;
    }
}
