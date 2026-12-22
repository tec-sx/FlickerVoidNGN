using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Threading;

using Straylight.Engine.Managers.Sound.Spatial;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Managers.Sound.Mixing;

/// <summary>
/// Mixes the voice table into the buses and the buses into one stereo output, always a whole block of 256 frames at a time, counting
/// the frames it has handed out: the clock everything is scheduled on. It takes the main thread's commands before each block and hands
/// back the slots of the voices that ended after it. It runs on the sound thread only and never allocates or locks.
/// </summary>
internal sealed unsafe class Mixer
{
    public const int BlockSamples = AudioFormat.BlockFrames * AudioFormat.Channels;

    /// <summary>The orders the main thread can queue between two blocks.</summary>
    public const int CommandCapacity = 1024;

    private const int BusCount = SoundManager.BusCount;
    private const float CutoffFollow = 0.1f;
    private const float WetFollow = 0.02f;
    private const float CutoffSnap = 50;

    // A new pitch is reached by a quarter of the way a block, half of it in some 13 ms, and at once from a hundredth of a semitone off.
    private const double PitchFollow = 0.25;
    private const double PitchSnap = 0.0006;

    /// <summary>Orders from the main thread.</summary>
    public readonly OneToOneQueue<MixerCommand> Commands = new OneToOneQueue<MixerCommand>(CommandCapacity);

    /// <summary>The slots of voices that ended, for the main thread; a slot ends once before the main thread frees it, so 64 is room for all.</summary>
    public readonly OneToOneQueue<int> Ended = new OneToOneQueue<int>(SoundManager.MaxVoices);

    private readonly VoiceTable _voices = new VoiceTable();
    private readonly Spatializer _spatializer;
    private readonly Reverb _reverb = new Reverb();
    private readonly Limiter _limiter;

    /// <summary>The buses' blocks, one after another in the order of <see cref="AudioBusType"/>.</summary>
    private readonly float[] _busBuffers = new float[BusCount * BlockSamples];
    private readonly float[] _busGain = new float[BusCount];
    private readonly float[] _busTargetGain = new float[BusCount];
    private readonly float[] _busCutoff = new float[BusCount];
    private readonly float[] _busTargetCutoff = new float[BusCount];
    private readonly float[] _busFilterLeft = new float[BusCount];
    private readonly float[] _busFilterRight = new float[BusCount];
    private readonly bool[] _busPaused = new bool[BusCount];

    // A paused bus fades out over one block and only then holds its voices, from the frame kept here.
    private readonly bool[] _busHeld = new bool[BusCount];
    private readonly long[] _busHeldSince = new long[BusCount];

    /// <summary>Whether a bus's block was written this block, so only those are cleared and mixed.</summary>
    private readonly bool[] _busWritten = new bool[BusCount];

    /// <summary>A voice's block as read, before its gains.</summary>
    private readonly float[] _read = new float[BlockSamples];

    /// <summary>A source's block for a 3D voice, before it is made mono.</summary>
    private readonly float[] _sourceBlock = new float[BlockSamples];
    private readonly float[] _mono = new float[AudioFormat.BlockFrames];
    private readonly float[] _send = new float[BlockSamples];

    /// <summary>The last block, when the device asked for less than all of it.</summary>
    private readonly float[] _out = new float[BlockSamples];
    private readonly int[] _endedInBlock = new int[SoundManager.MaxVoices];

    /// <summary>Peaks shared with the main thread: raised here, taken there.</summary>
    private readonly float[] _voicePeaks = new float[SoundManager.MaxVoices];
    private readonly float[] _busPeaks = new float[BusCount];
    private float _deepestCut;
    private Exception? _failure;
    private int _cleared;

    private int _endedCount;
    private float _wet;
    private bool _reverbHolds;
    private float _targetWet;

    /// <summary>The mixer frame the block being mixed starts on.</summary>
    private long _lateStarts;
    private long _latestStart;
    private long _blockStart;

    /// <summary>The frames of <see cref="_out"/> not handed out yet.</summary>
    private int _leftover;
    private long _position;

    public Mixer(Spatializer spatializer, bool limiterReadsAhead)
    {
        _spatializer = spatializer;
        _limiter = new Limiter(limiterReadsAhead);
        for (int bus = 0; bus < BusCount; bus++)
        {
            _busGain[bus] = 1;
            _busTargetGain[bus] = 1;
            _busCutoff[bus] = AudioFormat.NoCutoff;
            _busTargetCutoff[bus] = AudioFormat.NoCutoff;
        }
    }

    /// <summary>The frames handed out so far, read from any thread.</summary>
    public long Position
    {
        get
        {
            return Volatile.Read(ref _position);
        }
    }

    /// <summary>The voices kept on their grid (<see cref="VoiceDescription.CatchUp"/>) that were asked for after their start frame, so far.</summary>
    public long LateStarts
    {
        get
        {
            return Volatile.Read(ref _lateStarts);
        }
    }

    /// <summary>The most frames one of them missed.</summary>
    public long LatestStart
    {
        get
        {
            return Volatile.Read(ref _latestStart);
        }
    }

    /// <summary>Renders the next frames of interleaved stereo; a block asked for in part is kept, and its rest handed out first next time.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public void Render(Span<float> output)
    {
        int done = 0;
        if (_leftover > 0)
        {
            int kept = Math.Min(_leftover * 2, output.Length);
            ReadOnlySpan<float> rest = _out.AsSpan(BlockSamples - (_leftover * 2), kept);
            rest.CopyTo(output);
            done = kept;
            _leftover -= kept / 2;
        }

        while (output.Length - done >= BlockSamples)
        {
            Span<float> block = output.Slice(done, BlockSamples);
            RenderBlock(block);
            done += BlockSamples;
        }

        int left = output.Length - done;
        if (left > 0)
        {
            RenderBlock(_out);
            ReadOnlySpan<float> part = _out.AsSpan(0, left);
            part.CopyTo(output.Slice(done));
            _leftover = (BlockSamples - left) / 2;
        }

        long position = _position + (output.Length / AudioFormat.Channels);
        Volatile.Write(ref _position, position);
    }

    /// <summary>Copies the peaks since the last take into the arrays, by slot and by bus, and starts them again from silence.</summary>
    public void TakePeaks(float[] voices, float[] buses)
    {
        for (int slot = 0; slot < SoundManager.MaxVoices; slot++)
        {
            voices[slot] = Interlocked.Exchange(ref _voicePeaks[slot], 0);
        }

        for (int bus = 0; bus < BusCount; bus++)
        {
            buses[bus] = Interlocked.Exchange(ref _busPeaks[bus], 0);
        }
    }

    /// <summary>The lowest gain the limiter turned the mix down to since the last take; 1 when it never had to.</summary>
    public float TakeLimit()
    {
        float deepest = Interlocked.Exchange(ref _deepestCut, 0);
        return 1 - deepest;
    }

    /// <summary>The blocks silenced since the last take for holding a sample that is not finite.</summary>
    public int TakeCleared()
    {
        return Interlocked.Exchange(ref _cleared, 0);
    }

    /// <summary>The exception a sound source threw since the last take (its voice ended there), or null.</summary>
    public Exception? TakeFailure()
    {
        return Interlocked.Exchange(ref _failure, null);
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

    private static void RaisePeak(ref float shared, float peak)
    {
        float seen = Volatile.Read(ref shared);
        while (peak > seen)
        {
            float previous = Interlocked.CompareExchange(ref shared, peak, seen);
            if (previous == seen)
            {
                return;
            }

            seen = previous;
        }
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
    /// Adds the samples at their gains (interleaved, starting on a left one) to <paramref name="into"/>, and to the send when there is
    /// one, and returns the peak grown by the loudest of them: the same sums as frame by frame, a vector at a time.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static float MixSteady(ReadOnlySpan<float> samples, Vector<float> gains, Span<float> into, Span<float> send, float peak)
    {
        int width = Vector<float>.Count;
        int whole = samples.Length - (samples.Length % width);
        ReadOnlySpan<Vector<float>> sampleVectors = MemoryMarshal.Cast<float, Vector<float>>(samples.Slice(0, whole));
        Span<Vector<float>> intoVectors = MemoryMarshal.Cast<float, Vector<float>>(into.Slice(0, whole));
        bool sends = !send.IsEmpty;
        Vector<float> loudest = Vector<float>.Zero;
        if (sends)
        {
            Span<Vector<float>> sendVectors = MemoryMarshal.Cast<float, Vector<float>>(send.Slice(0, whole));
            for (int index = 0; index < sampleVectors.Length; index++)
            {
                Vector<float> heard = sampleVectors[index] * gains;
                Vector<float> size = Vector.Abs(heard);
                loudest = Vector.Max(loudest, size);
                intoVectors[index] += heard;
                sendVectors[index] += heard;
            }
        }
        else
        {
            for (int index = 0; index < sampleVectors.Length; index++)
            {
                Vector<float> heard = sampleVectors[index] * gains;
                Vector<float> size = Vector.Abs(heard);
                loudest = Vector.Max(loudest, size);
                intoVectors[index] += heard;
            }
        }

        for (int index = 0; index < width; index++)
        {
            peak = MathF.Max(peak, loudest[index]);
        }

        for (int index = whole; index < samples.Length; index++)
        {
            float heard = samples[index] * gains[index % width];
            float size = MathF.Abs(heard);
            peak = MathF.Max(peak, size);
            into[index] += heard;
            if (sends)
            {
                send[index] += heard;
            }
        }

        return peak;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void RenderBlock(Span<float> output)
    {
        TakeCommands();
        for (int bus = 0; bus < BusCount; bus++)
        {
            if (_busWritten[bus])
            {
                _busBuffers.AsSpan(bus * BlockSamples, BlockSamples).Clear();
                _busWritten[bus] = false;
            }
        }

        int row = 0;
        while (row < _voices.Active)
        {
            bool ended = MixRow(row);
            if (ended)
            {
                EndRow(row);
            }
            else
            {
                row++;
            }
        }

        _wet += (_targetWet - _wet) * WetFollow;
        bool rings = _wet > 0.0001f || _targetWet > 0;
        Span<float> send = default;
        if (rings)
        {
            send = _send;
            send.Clear();
            _reverbHolds = true;
        }
        else if (_reverbHolds)
        {
            // The room was left: what its lines still hold would come back as a ghost in the next room.
            _reverb.Clear();
            _reverbHolds = false;
            _wet = 0;
        }

        Span<float> master = _busBuffers.AsSpan(0, BlockSamples);
        for (int bus = 1; bus < BusCount; bus++)
        {
            if (!_busWritten[bus] && IsBusQuiet(bus))
            {
                _busCutoff[bus] = Follow(_busCutoff[bus], _busTargetCutoff[bus]);
                continue;
            }

            Span<float> buffer = _busBuffers.AsSpan(bus * BlockSamples, BlockSamples);
            AudioBusType type = (AudioBusType)bus;
            bool sends = type == AudioBusType.Ambience || type == AudioBusType.Effects || type == AudioBusType.Dialogue;
            if (sends)
            {
                MixBus(bus, buffer, master, send);
            }
            else
            {
                MixBus(bus, buffer, master, default);
            }

            _busWritten[0] = true;
        }

        if (rings)
        {
            _reverb.Process(send, master, _wet);
            _busWritten[0] = true;
        }

        output.Clear();
        if (_busWritten[0] || !IsBusQuiet(0))
        {
            MixBus(0, master, output, default);
        }
        else
        {
            _busCutoff[0] = Follow(_busCutoff[0], _busTargetCutoff[0]);
        }

        float cut = _limiter.Process(output);
        if (Finite.Is(output))
        {
            RaisePeak(ref _deepestCut, cut);
        }
        else
        {
            StartAgain(output);
        }

        HoldPausedBuses();
        _blockStart += AudioFormat.BlockFrames;
        for (int index = 0; index < _endedCount; index++)
        {
            Ended.TryAdd(in _endedInBlock[index]);
        }

        _endedCount = 0;
    }

    /// <summary>
    /// A block holding a sample that is not finite is silence, and everything that remembers what it heard forgets it: the reverb, the
    /// buses' and the voices' filters, the 3D effects, the wet level and the limiter. Otherwise that sample would stay in them for good.
    /// </summary>
    private void StartAgain(Span<float> output)
    {
        output.Clear();
        _reverb.Clear();
        _limiter.StartAgain();
        _wet = 0;
        for (int bus = 0; bus < BusCount; bus++)
        {
            _busFilterLeft[bus] = 0;
            _busFilterRight[bus] = 0;
        }

        VoiceTable voices = _voices;
        for (int row = 0; row < voices.Active; row++)
        {
            voices.FilterLeft[row] = 0;
            voices.FilterRight[row] = 0;
            if (voices.Spatial[row])
            {
                _spatializer.Forget(voices.Slot[row]);
            }
        }

        Interlocked.Increment(ref _cleared);
    }

    /// <summary>Whether a bus with nothing written into it would add nothing: its filter holds silence and its gain is not moving.</summary>
    private bool IsBusQuiet(int bus)
    {
        return _busFilterLeft[bus] == 0 && _busFilterRight[bus] == 0 && _busGain[bus] == BusTarget(bus);
    }

    /// <summary>Filters a bus's block and adds it at its gain, ramped across the block, to <paramref name="into"/> and the send.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void MixBus(int bus, Span<float> buffer, Span<float> into, Span<float> send)
    {
        float cutoff = Follow(_busCutoff[bus], _busTargetCutoff[bus]);
        _busCutoff[bus] = cutoff;
        LowPass.Process(buffer, cutoff, ref _busFilterLeft[bus], ref _busFilterRight[bus]);
        float gain = _busGain[bus];
        float target = BusTarget(bus);
        float peak = 0;
        if (gain == target)
        {
            Vector<float> gains = new Vector<float>(gain);
            peak = MixSteady(buffer, gains, into, send, peak);
            RaisePeak(ref _busPeaks[bus], peak);
            return;
        }

        int frames = buffer.Length / AudioFormat.Channels;
        float step = (target - gain) / frames;
        bool sends = !send.IsEmpty;
        for (int frame = 0; frame < frames; frame++)
        {
            gain += step;
            float left = buffer[frame * 2] * gain;
            float right = buffer[(frame * 2) + 1] * gain;
            float sizeLeft = MathF.Abs(left);
            float sizeRight = MathF.Abs(right);
            float size = MathF.Max(sizeLeft, sizeRight);
            peak = MathF.Max(peak, size);
            into[frame * 2] += left;
            into[(frame * 2) + 1] += right;
            if (sends)
            {
                send[frame * 2] += left;
                send[(frame * 2) + 1] += right;
            }
        }

        _busGain[bus] = target;
        RaisePeak(ref _busPeaks[bus], peak);
    }

    /// <summary>Mixes one voice's part of the block into its bus; true when the voice ended in it.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private bool MixRow(int row)
    {
        VoiceTable voices = _voices;
        AudioBusType bus = voices.Bus[row];
        if (_busHeld[(int)bus])
        {
            return false;
        }

        long wait = voices.Start[row] - _blockStart;
        if (wait >= AudioFormat.BlockFrames)
        {
            return false;
        }

        int offset = 0;
        if (wait > 0)
        {
            offset = (int)wait;
        }

        if (voices.SkipLeft[row] > 0)
        {
            int passing = PassOn(row);
            if (passing != 0)
            {
                return passing == 2;
            }
        }

        if (voices.Step[row] != voices.TargetStep[row])
        {
            FollowPitch(row);
        }

        int wanted = AudioFormat.BlockFrames - offset;
        int slot = voices.Slot[row];
        _busWritten[(int)bus] = true;
        long first = _blockStart + offset;
        if (CanMixStraight(row, first + wanted))
        {
            Span<float> straightInto = _busBuffers.AsSpan(((int)bus * BlockSamples) + (offset * 2), wanted * 2);
            int mixed = MixClipStraight(row, slot, straightInto);
            return mixed < wanted;
        }

        Span<float> played;
        int read;
        if (voices.Spatial[row])
        {
            Span<float> mono = _mono;
            mono.Slice(0, offset).Clear();
            Span<float> heard = mono.Slice(offset, wanted);
            read = ReadMono(row, heard);
            mono.Slice(offset + read).Clear();
            _spatializer.Apply(slot, mono, _read);
            played = _read.AsSpan(offset * 2, read * 2);
        }
        else
        {
            Span<float> block = _read.AsSpan(0, wanted * 2);
            read = ReadStereo(row, block);
            played = block.Slice(0, read * 2);
        }

        float cutoff = Follow(voices.Cutoff[row], voices.TargetCutoff[row]);
        voices.Cutoff[row] = cutoff;
        LowPass.Process(played, cutoff, ref voices.FilterLeft[row], ref voices.FilterRight[row]);
        Span<float> into = _busBuffers.AsSpan(((int)bus * BlockSamples) + (offset * 2), wanted * 2);
        float leftStep = (voices.TargetLeft[row] - voices.Left[row]) / wanted;
        float rightStep = (voices.TargetRight[row] - voices.Right[row]) / wanted;
        float peak = 0;
        if (IsSteady(row, leftStep, rightStep, first + read))
        {
            Vector<float> gains = EarGains(voices.Left[row], voices.Right[row]);
            peak = MixSteady(played, gains, into, default, peak);
            RaisePeak(ref _voicePeaks[slot], peak);
            return read < wanted;
        }

        bool faded = false;
        float left = voices.Left[row];
        float right = voices.Right[row];
        for (int frame = 0; frame < read; frame++)
        {
            left += leftStep;
            right += rightStep;
            if (voices.StopAt[row] >= 0 && voices.FadeTotal[row] == 0 && first + frame >= voices.StopAt[row])
            {
                if (voices.StopFade[row] <= 0)
                {
                    faded = true;
                    break;
                }

                voices.FadeTotal[row] = voices.StopFade[row];
                voices.FadeLeft[row] = voices.StopFade[row];
            }

            float fade = 1;
            if (voices.FadeTotal[row] > 0)
            {
                fade = voices.FadeLeft[row] / (float)voices.FadeTotal[row];
                voices.FadeLeft[row]--;
                if (voices.FadeLeft[row] <= 0)
                {
                    faded = true;
                    break;
                }
            }

            if (voices.FadeInDone[row] < voices.FadeInTotal[row])
            {
                fade *= voices.FadeInDone[row] / (float)voices.FadeInTotal[row];
                voices.FadeInDone[row]++;
            }

            float heardLeft = played[frame * 2] * left * fade;
            float heardRight = played[(frame * 2) + 1] * right * fade;
            float sizeLeft = MathF.Abs(heardLeft);
            float sizeRight = MathF.Abs(heardRight);
            float size = MathF.Max(sizeLeft, sizeRight);
            peak = MathF.Max(peak, size);
            into[frame * 2] += heardLeft;
            into[(frame * 2) + 1] += heardRight;
        }

        voices.Left[row] = voices.TargetLeft[row];
        voices.Right[row] = voices.TargetRight[row];
        RaisePeak(ref _voicePeaks[slot], peak);
        return faded || read < wanted;
    }

    /// <summary>
    /// Whether a voice can be mixed straight from its clip into its bus in one pass: a clip at the mixer's rate, unfiltered, its gains,
    /// fades and stop not moving before <paramref name="end"/>. Most voices are, most of the time.
    /// </summary>
    private bool CanMixStraight(int row, long end)
    {
        VoiceTable voices = _voices;
        if (voices.Spatial[row] || voices.Source[row] != null || !IsOnFrames(row))
        {
            return false;
        }

        if (voices.Cutoff[row] < AudioFormat.NoCutoff || voices.TargetCutoff[row] < AudioFormat.NoCutoff)
        {
            return false;
        }

        if (voices.Left[row] != voices.TargetLeft[row] || voices.Right[row] != voices.TargetRight[row])
        {
            return false;
        }

        if (voices.FadeTotal[row] > 0 || voices.FadeInDone[row] < voices.FadeInTotal[row])
        {
            return false;
        }

        return voices.StopAt[row] < 0 || voices.StopAt[row] >= end;
    }

    /// <summary>Mixes a steady clip voice from the clip's memory into its bus, wrapping where it loops; returns the frames it mixed.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private int MixClipStraight(int row, int slot, Span<float> into)
    {
        VoiceTable voices = _voices;
        float* samples = voices.Samples[row];
        int channels = voices.Channels[row];
        long frames = voices.Frames[row];
        bool loops = voices.Loops[row];
        long at = (long)voices.Position[row];
        float left = voices.Left[row];
        float right = voices.Right[row];
        float lastLeft = voices.FilterLeft[row];
        float lastRight = voices.FilterRight[row];
        int wanted = into.Length / 2;
        int written = 0;
        float peak = 0;
        if (frames == 0)
        {
            return 0;
        }

        Vector<float> gains = EarGains(left, right);
        while (written < wanted)
        {
            if (at >= frames)
            {
                if (!loops)
                {
                    break;
                }

                at = 0;
            }

            int count = (int)Math.Min(wanted - written, frames - at);
            Span<float> part = into.Slice(written * 2, count * 2);
            if (channels == 2)
            {
                ReadOnlySpan<float> from = new ReadOnlySpan<float>(samples + (at * 2), count * 2);
                peak = MixSteady(from, gains, part, default, peak);
                lastLeft = from[(count * 2) - 2];
                lastRight = from[(count * 2) - 1];
            }
            else
            {
                ReadOnlySpan<float> from = new ReadOnlySpan<float>(samples + at, count);
                float loudest = MixMono(from, left, right, part);
                peak = MathF.Max(peak, loudest);
                lastLeft = from[count - 1];
                lastRight = lastLeft;
            }

            written += count;
            at += count;
        }

        // The filter follows the samples as an unfiltered voice's does, so a cutoff set later starts without a click.
        voices.Position[row] = at;
        voices.FilterLeft[row] = lastLeft;
        voices.FilterRight[row] = lastRight;
        RaisePeak(ref _voicePeaks[slot], peak);
        return written;
    }

    /// <summary>
    /// Adds mono samples to interleaved stereo at a gain for each ear and returns the loudest sample heard. With 256-bit vectors, each
    /// eight samples are spread to sixteen by two shuffles; the sums are the same as frame by frame.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static float MixMono(ReadOnlySpan<float> mono, float left, float right, Span<float> into)
    {
        int index = 0;
        float loudestSample = 0;
        ref float monoStart = ref MemoryMarshal.GetReference(mono);
        ref float intoStart = ref MemoryMarshal.GetReference(into);
        if (Vector256.IsHardwareAccelerated && mono.Length >= Vector256<float>.Count)
        {
            Vector256<float> gains = Vector256.Create(left, right, left, right, left, right, left, right);
            Vector256<int> lower = Vector256.Create(0, 0, 1, 1, 2, 2, 3, 3);
            Vector256<int> upper = Vector256.Create(4, 4, 5, 5, 6, 6, 7, 7);
            Vector256<float> loudest = Vector256<float>.Zero;
            int whole = mono.Length - (mono.Length % Vector256<float>.Count);
            for (; index < whole; index += Vector256<float>.Count)
            {
                Vector256<float> samples = Vector256.LoadUnsafe(ref monoStart, (nuint)index);
                Vector256<float> size = Vector256.Abs(samples);
                loudest = Vector256.Max(loudest, size);
                Vector256<float> spreadLower = Vector256.Shuffle(samples, lower);
                Vector256<float> spreadUpper = Vector256.Shuffle(samples, upper);
                nuint at = (nuint)(index * 2);
                Vector256<float> intoLower = Vector256.LoadUnsafe(ref intoStart, at);
                Vector256<float> intoUpper = Vector256.LoadUnsafe(ref intoStart, at + (nuint)Vector256<float>.Count);
                Vector256<float> heardLower = spreadLower * gains;
                Vector256<float> heardUpper = spreadUpper * gains;
                Vector256<float> sumLower = intoLower + heardLower;
                Vector256<float> sumUpper = intoUpper + heardUpper;
                sumLower.StoreUnsafe(ref intoStart, at);
                sumUpper.StoreUnsafe(ref intoStart, at + (nuint)Vector256<float>.Count);
            }

            for (int lane = 0; lane < Vector256<float>.Count; lane++)
            {
                loudestSample = MathF.Max(loudestSample, loudest.GetElement(lane));
            }
        }

        for (; index < mono.Length; index++)
        {
            float sample = Unsafe.Add(ref monoStart, index);
            float size = MathF.Abs(sample);
            loudestSample = MathF.Max(loudestSample, size);
            into[index * 2] += sample * left;
            into[(index * 2) + 1] += sample * right;
        }

        float leftSize = MathF.Abs(left);
        float rightSize = MathF.Abs(right);
        float gain = MathF.Max(leftSize, rightSize);
        return loudestSample * gain;
    }

    /// <summary>Whether a voice keeps its gains, fades and stop through the frames before <paramref name="end"/>.</summary>
    private bool IsSteady(int row, float leftStep, float rightStep, long end)
    {
        VoiceTable voices = _voices;
        if (leftStep != 0 || rightStep != 0 || voices.FadeTotal[row] > 0 || voices.FadeInDone[row] < voices.FadeInTotal[row])
        {
            return false;
        }

        return voices.StopAt[row] < 0 || voices.StopAt[row] >= end;
    }

    private void FollowPitch(int row)
    {
        double target = _voices.TargetStep[row];
        double difference = target - _voices.Step[row];
        if (Math.Abs(difference) <= PitchSnap)
        {
            _voices.Step[row] = target;
            return;
        }

        _voices.Step[row] += difference * PitchFollow;
    }

    /// <summary>Whether a clip voice reads its clip frame by frame: at the mixer's own pitch, and not between two frames, where another pitch may leave it.</summary>
    private bool IsOnFrames(int row)
    {
        double position = _voices.Position[row];
        return _voices.Step[row] == 1.0 && position == Math.Floor(position);
    }

    /// <summary>A voice's next frames as interleaved stereo; fewer than asked when it ended.</summary>
    private int ReadStereo(int row, Span<float> stereo)
    {
        ISoundSource? source = _voices.Source[row];
        if (source != null)
        {
            return ReadSource(source, stereo);
        }

        if (IsOnFrames(row))
        {
            return ReadClipStraight(row, stereo);
        }

        return ReadClipPitched(row, stereo);
    }

    /// <summary>A voice's next frames as mono, for its direction: a stereo clip or source is the mean of its ears.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private int ReadMono(int row, Span<float> mono)
    {
        VoiceTable voices = _voices;
        ISoundSource? source = voices.Source[row];
        if (source != null)
        {
            Span<float> stereo = _sourceBlock.AsSpan(0, mono.Length * 2);
            int got = ReadSource(source, stereo);
            for (int frame = 0; frame < got; frame++)
            {
                mono[frame] = (stereo[frame * 2] + stereo[(frame * 2) + 1]) * 0.5f;
            }

            return got;
        }

        if (IsOnFrames(row))
        {
            return ReadMonoStraight(row, mono);
        }

        float* samples = voices.Samples[row];
        int channels = voices.Channels[row];
        int frames = voices.Frames[row];
        bool loops = voices.Loops[row];
        double step = voices.Step[row];
        double position = voices.Position[row];
        int written = 0;
        if (frames == 0)
        {
            return 0;
        }

        while (written < mono.Length)
        {
            if (position >= frames)
            {
                if (!loops)
                {
                    break;
                }

                position %= frames;
            }

            // The frames whose two samples both lie inside the clip need no test for its end.
            int run = InsideRun(position, step, frames, mono.Length - written);
            if (channels == 1)
            {
                for (int frame = 0; frame < run; frame++)
                {
                    int index = (int)position;
                    float blend = (float)(position - index);
                    float here = samples[index];
                    float there = samples[index + 1];
                    mono[written + frame] = here + ((there - here) * blend);
                    position += step;
                }
            }
            else
            {
                for (int frame = 0; frame < run; frame++)
                {
                    int index = (int)position;
                    float blend = (float)(position - index);
                    float here = (samples[index * 2] + samples[(index * 2) + 1]) * 0.5f;
                    float there = (samples[(index * 2) + 2] + samples[(index * 2) + 3]) * 0.5f;
                    mono[written + frame] = here + ((there - here) * blend);
                    position += step;
                }
            }

            written += run;
            if (written < mono.Length && position < frames)
            {
                int index = (int)position;
                float blend = (float)(position - index);
                int next = NextFrame(index, frames, loops);
                float here = samples[index * channels];
                float there = samples[next * channels];
                if (channels == 2)
                {
                    here = (here + samples[(index * 2) + 1]) * 0.5f;
                    there = (there + samples[(next * 2) + 1]) * 0.5f;
                }

                mono[written] = here + ((there - here) * blend);
                position += step;
                written++;
            }
        }

        voices.Position[row] = position;
        return written;
    }

    /// <summary>A clip at the mixer's rate and its own pitch as mono: a mono clip copied as it is, a stereo one the mean of its ears.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private int ReadMonoStraight(int row, Span<float> mono)
    {
        VoiceTable voices = _voices;
        float* samples = voices.Samples[row];
        int channels = voices.Channels[row];
        long frames = voices.Frames[row];
        bool loops = voices.Loops[row];
        long at = (long)voices.Position[row];
        int written = 0;
        if (frames == 0)
        {
            return 0;
        }

        while (written < mono.Length)
        {
            if (at >= frames)
            {
                if (!loops)
                {
                    break;
                }

                at = 0;
            }

            int count = (int)Math.Min(mono.Length - written, frames - at);
            Span<float> into = mono.Slice(written, count);
            if (channels == 1)
            {
                ReadOnlySpan<float> from = new ReadOnlySpan<float>(samples + at, count);
                from.CopyTo(into);
            }
            else
            {
                float* from = samples + (at * 2);
                for (int frame = 0; frame < count; frame++)
                {
                    into[frame] = (from[frame * 2] + from[(frame * 2) + 1]) * 0.5f;
                }
            }

            written += count;
            at += count;
        }

        voices.Position[row] = at;
        return written;
    }

    /// <summary>How many frames from <paramref name="position"/> on, at most <paramref name="most"/>, read a sample and the one after it inside the clip.</summary>
    private static int InsideRun(double position, double step, int frames, int most)
    {
        double room = (frames - 1) - position;
        if (room <= 0)
        {
            return 0;
        }

        double fit = room / step;
        if (fit >= most)
        {
            return most;
        }

        return (int)fit;
    }

    /// <summary>The frame after the last one: the first when the clip loops, else the last again.</summary>
    private static int NextFrame(int index, int frames, bool loops)
    {
        int next = index + 1;
        if (next < frames)
        {
            return next;
        }

        if (loops)
        {
            return 0;
        }

        return index;
    }

    /// <summary>A clip at the mixer's rate and its own pitch: its frames copied as they are, mono to both ears.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private int ReadClipStraight(int row, Span<float> stereo)
    {
        VoiceTable voices = _voices;
        float* samples = voices.Samples[row];
        int channels = voices.Channels[row];
        long frames = voices.Frames[row];
        bool loops = voices.Loops[row];
        long at = (long)voices.Position[row];
        int wanted = stereo.Length / 2;
        int written = 0;
        if (frames == 0)
        {
            return 0;
        }

        while (written < wanted)
        {
            if (at >= frames)
            {
                if (!loops)
                {
                    break;
                }

                at = 0;
            }

            int count = (int)Math.Min(wanted - written, frames - at);
            Span<float> into = stereo.Slice(written * 2, count * 2);
            if (channels == 2)
            {
                ReadOnlySpan<float> from = new ReadOnlySpan<float>(samples + (at * 2), count * 2);
                from.CopyTo(into);
            }
            else
            {
                float* from = samples + at;
                for (int frame = 0; frame < count; frame++)
                {
                    float sample = from[frame];
                    into[frame * 2] = sample;
                    into[(frame * 2) + 1] = sample;
                }
            }

            written += count;
            at += count;
        }

        voices.Position[row] = at;
        return written;
    }

    /// <summary>A clip at another rate or pitch, resampled to the mixer's by linear interpolation.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private int ReadClipPitched(int row, Span<float> stereo)
    {
        VoiceTable voices = _voices;
        float* samples = voices.Samples[row];
        int channels = voices.Channels[row];
        int frames = voices.Frames[row];
        bool loops = voices.Loops[row];
        double step = voices.Step[row];
        double position = voices.Position[row];
        int wanted = stereo.Length / 2;
        int written = 0;
        if (frames == 0)
        {
            return 0;
        }

        while (written < wanted)
        {
            if (position >= frames)
            {
                if (!loops)
                {
                    break;
                }

                position %= frames;
            }

            // The frames whose two samples both lie inside the clip need no test for its end.
            int run = InsideRun(position, step, frames, wanted - written);
            if (channels == 1)
            {
                for (int frame = 0; frame < run; frame++)
                {
                    int index = (int)position;
                    float blend = (float)(position - index);
                    float here = samples[index];
                    float there = samples[index + 1];
                    float sample = here + ((there - here) * blend);
                    int at = (written + frame) * 2;
                    stereo[at] = sample;
                    stereo[at + 1] = sample;
                    position += step;
                }
            }
            else
            {
                for (int frame = 0; frame < run; frame++)
                {
                    int index = (int)position;
                    float blend = (float)(position - index);
                    float* here = samples + (index * 2);
                    float left = here[0] + ((here[2] - here[0]) * blend);
                    float right = here[1] + ((here[3] - here[1]) * blend);
                    int at = (written + frame) * 2;
                    stereo[at] = left;
                    stereo[at + 1] = right;
                    position += step;
                }
            }

            written += run;
            if (written < wanted && position < frames)
            {
                int index = (int)position;
                float blend = (float)(position - index);
                int next = NextFrame(index, frames, loops);
                float hereLeft = samples[index * channels];
                float thereLeft = samples[next * channels];
                float left = hereLeft + ((thereLeft - hereLeft) * blend);
                float right = left;
                if (channels == 2)
                {
                    float hereRight = samples[(index * 2) + 1];
                    float thereRight = samples[(next * 2) + 1];
                    right = hereRight + ((thereRight - hereRight) * blend);
                }

                stereo[written * 2] = left;
                stereo[(written * 2) + 1] = right;
                position += step;
                written++;
            }
        }

        voices.Position[row] = position;
        return written;
    }

    /// <summary>A source's block; a source that throws has ended, and its exception waits for the main thread.</summary>
    private int ReadSource(ISoundSource source, Span<float> stereo)
    {
        try
        {
            return source.Read(stereo);
        }
        catch (Exception exception)
        {
            Interlocked.Exchange(ref _failure, exception);
            return 0;
        }
    }

    private void TakeCommands()
    {
        MixerCommand command;
        while (Commands.TryTake(out command))
        {
            switch (command.Kind)
            {
                case MixerCommandKind.Play:
                    Play(in command);
                    break;
                case MixerCommandKind.SetVoice:
                    SetVoice(in command);
                    break;
                case MixerCommandKind.SetDirection:
                    _spatializer.SetDirection(command.Slot, command.A, command.B, command.C, command.D);
                    break;
                case MixerCommandKind.SetPitch:
                    SetPitch(in command);
                    break;
                case MixerCommandKind.Stop:
                    Stop(in command);
                    break;
                case MixerCommandKind.StopAt:
                    StopAt(in command);
                    break;
                case MixerCommandKind.SetBus:
                    _busTargetGain[(int)command.Bus] = command.A;
                    _busTargetCutoff[(int)command.Bus] = command.B;
                    break;
                case MixerCommandKind.PauseBus:
                    PauseBus((int)command.Bus, (command.Flags & MixerCommand.PausedFlag) != 0);
                    break;
                case MixerCommandKind.SetReverb:
                    _targetWet = command.A;
                    _reverb.Size = command.B;
                    _reverb.Damping = command.C;
                    break;
                case MixerCommandKind.SetLimiter:
                    _limiter.InputGain = command.A;
                    _limiter.Ceiling = command.B;
                    break;
            }
        }
    }

    private void Play(in MixerCommand command)
    {
        VoiceTable voices = _voices;
        int slot = command.Slot;
        int row = voices.Add(slot);
        voices.Bus[row] = command.Bus;
        voices.Left[row] = command.A;
        voices.Right[row] = command.B;
        voices.TargetLeft[row] = command.A;
        voices.TargetRight[row] = command.B;
        voices.Cutoff[row] = command.C;
        voices.TargetCutoff[row] = command.C;
        voices.FilterLeft[row] = 0;
        voices.FilterRight[row] = 0;
        voices.Start[row] = command.Frame;
        voices.FadeLeft[row] = 0;
        voices.FadeTotal[row] = 0;
        voices.FadeInDone[row] = 0;
        voices.FadeInTotal[row] = command.Frames;
        voices.StopAt[row] = -1;
        voices.StopFade[row] = 0;
        voices.Loops[row] = (command.Flags & MixerCommand.LoopsFlag) != 0;
        voices.Position[row] = 0;
        voices.SkipLeft[row] = 0;
        SoundClip? clip = command.Clip;
        if (clip != null)
        {
            voices.Samples[row] = clip.SamplesSoFar.Pointer;
            voices.Channels[row] = clip.Channels;
            voices.Frames[row] = clip.Frames;
            voices.Step[row] = command.D;
            voices.TargetStep[row] = command.D;
            voices.Source[row] = null;
        }
        else
        {
            voices.Samples[row] = null;
            voices.Channels[row] = AudioFormat.Channels;
            voices.Frames[row] = 0;
            voices.Step[row] = 1;
            voices.TargetStep[row] = 1;
            voices.Source[row] = command.Source;
        }

        bool spatial = (command.Flags & MixerCommand.SpatialFlag) != 0;
        voices.Spatial[row] = spatial;
        if (spatial)
        {
            _spatializer.Reset(slot);
        }

        Volatile.Write(ref _voicePeaks[slot], 0);
        if ((command.Flags & MixerCommand.CatchUpFlag) != 0)
        {
            bool playing = CatchUp(row);
            if (!playing)
            {
                EndRow(row);
            }
        }
    }

    /// <summary>
    /// A bus that is paused fades out over the next block and is held from the one after (<see cref="HoldPausedBuses"/>). One that
    /// goes on fades in over a block, and the starts and stops its voices had still ahead of them move on by the frames it was held,
    /// so a stop two seconds ahead is still two seconds of playing ahead.
    /// </summary>
    private void PauseBus(int bus, bool paused)
    {
        _busPaused[bus] = paused;
        if (paused || !_busHeld[bus])
        {
            return;
        }

        _busHeld[bus] = false;
        long since = _busHeldSince[bus];
        long held = _blockStart - since;
        VoiceTable voices = _voices;
        for (int row = 0; row < voices.Active; row++)
        {
            if ((int)voices.Bus[row] != bus)
            {
                continue;
            }

            if (voices.Start[row] >= since)
            {
                voices.Start[row] += held;
            }

            if (voices.StopAt[row] >= since)
            {
                voices.StopAt[row] += held;
            }
        }
    }

    /// <summary>After a block: the buses paused during it have faded out, and hold their voices from the next frame on.</summary>
    private void HoldPausedBuses()
    {
        for (int bus = 0; bus < BusCount; bus++)
        {
            if (_busPaused[bus] && !_busHeld[bus])
            {
                _busHeld[bus] = true;
                _busHeldSince[bus] = _blockStart + AudioFormat.BlockFrames;
            }
        }
    }

    /// <summary>Where a bus's gain is going: its own, or 0 while it is paused.</summary>
    private float BusTarget(int bus)
    {
        if (_busPaused[bus])
        {
            return 0;
        }

        return _busTargetGain[bus];
    }

    /// <summary>Moves a voice whose start frame has passed on to where it would be by now; false when it would have ended.</summary>
    private bool CatchUp(int row)
    {
        VoiceTable voices = _voices;
        long missed = _blockStart - voices.Start[row];
        if (missed <= 0)
        {
            return true;
        }

        Volatile.Write(ref _lateStarts, _lateStarts + 1);
        Volatile.Write(ref _latestStart, Math.Max(_latestStart, missed));
        ISoundSource? source = voices.Source[row];
        if (source == null)
        {
            double position = voices.Position[row] + (missed * voices.Step[row]);
            int frames = voices.Frames[row];
            if (position >= frames)
            {
                if (!voices.Loops[row] || frames == 0)
                {
                    return false;
                }

                position %= frames;
            }

            voices.Position[row] = position;
            return true;
        }

        // A source is passed on as its voice is mixed, block by block if it must work through what it missed.
        voices.SkipLeft[row] = missed;
        return true;
    }

    /// <summary>
    /// Passes a late source voice on by what it missed; 0 when it is where it would be and sounds now, 1 while it has more to pass
    /// and stays silent for this block, and 2 when it ended in what it missed.
    /// </summary>
    private int PassOn(int row)
    {
        VoiceTable voices = _voices;
        long left = voices.SkipLeft[row];
        long passed = 0;
        try
        {
            passed = voices.Source[row]!.Skip(left);
        }
        catch (Exception exception)
        {
            Interlocked.Exchange(ref _failure, exception);
        }

        if (passed <= 0)
        {
            return 2;
        }

        left -= Math.Min(passed, left);
        if (left > 0)
        {
            voices.SkipLeft[row] = left + AudioFormat.BlockFrames;
            return 1;
        }

        voices.SkipLeft[row] = 0;
        return 0;
    }

    private void SetVoice(in MixerCommand command)
    {
        int row = _voices.RowOfSlot[command.Slot];
        if (row < 0)
        {
            return;
        }

        _voices.TargetLeft[row] = command.A;
        _voices.TargetRight[row] = command.B;
        _voices.TargetCutoff[row] = command.C;
    }

    /// <summary>A clip voice's pitch, followed from block to block; a source plays at its own.</summary>
    private void SetPitch(in MixerCommand command)
    {
        int row = _voices.RowOfSlot[command.Slot];
        if (row >= 0 && _voices.Source[row] == null)
        {
            _voices.TargetStep[row] = command.A;
        }
    }

    private void Stop(in MixerCommand command)
    {
        VoiceTable voices = _voices;
        int row = voices.RowOfSlot[command.Slot];
        if (row < 0)
        {
            return;
        }

        if (command.Frames <= 0 || voices.Start[row] > _blockStart)
        {
            EndRow(row);
            return;
        }

        if (voices.FadeTotal[row] == 0)
        {
            voices.FadeTotal[row] = command.Frames;
            voices.FadeLeft[row] = command.Frames;
        }
    }

    private void StopAt(in MixerCommand command)
    {
        VoiceTable voices = _voices;
        int row = voices.RowOfSlot[command.Slot];
        if (row < 0)
        {
            return;
        }

        if (command.Frame <= voices.Start[row])
        {
            EndRow(row);
            return;
        }

        voices.StopAt[row] = command.Frame;
        voices.StopFade[row] = command.Frames;
    }

    /// <summary>Ends a row's voice; its slot is told to the main thread once the block is mixed.</summary>
    private void EndRow(int row)
    {
        _endedInBlock[_endedCount] = _voices.Slot[row];
        _endedCount++;
        _voices.RemoveAt(row);
    }
}
