using Microsoft.Extensions.Logging;

using Straylight.Engine.Services.Configuration;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Memory;
using Straylight.Engine.Services.Resources;
using Straylight.Engine.Threads;

namespace Straylight.Engine.Sound.Tests;

/// <summary>
/// Makes the Sound Manager under test over files kept in memory, without a device unless the test asks for SDL's dummy driver, with
/// clips of known samples to play and the frames it renders to hear. Disposing it checks every clip was given back.
/// </summary>
internal sealed class SoundManagerTestsBuilder : IDisposable
{
    private readonly MemoryFileSource _files = new MemoryFileSource("Test files");
    private readonly MemoryLogOutput _output = new MemoryLogOutput(256, 65536);
    private readonly SoundOptions _options = new SoundOptions();
    private Log? _log;
    private MemoryManager? _memory;
    private ResourceManager? _resources;
    private ConfigurationManager? _configuration;
    private ThreadManager? _threads;
    private SoundManager? _sound;
    private int _workers;

    public SoundManagerTestsBuilder()
    {
        _options.LimiterReadsAhead = false;
    }

    public MemoryFileSource Files => _files;

    public SoundManager Sound => _sound!;

    public MemoryManager Memory => _memory!;

    public ConfigurationManager Configuration => _configuration!;

    public ResourceManager Resources => _resources!;

    /// <summary>A device on SDL's dummy driver, which pulls the mixer at the real pace and plays to nowhere.</summary>
    public SoundManagerTestsBuilder WithDummyDevice(int bufferFrames)
    {
        _options.OpenDevice = true;
        _options.Driver = "dummy";
        _options.BufferFrames = bufferFrames;
        return this;
    }

    /// <summary>Worker threads, so clips are made in the background; without any they are made at once.</summary>
    public SoundManagerTestsBuilder WithWorkers(int workers)
    {
        _workers = workers;
        return this;
    }

    public SoundManagerTestsBuilder WithPanning()
    {
        _options.HeadRelated = false;
        return this;
    }

    public SoundManagerTestsBuilder WithALimiterThatReadsAhead()
    {
        _options.LimiterReadsAhead = true;
        return this;
    }

    /// <summary>Whether the clip's samples are made within 20 seconds; on a slow machine the job that makes them goes on at each update.</summary>
    public bool WaitFor(SoundClip clip)
    {
        return SpinWait.SpinUntil(() => IsReadyAfterAnUpdate(clip), TimeSpan.FromSeconds(20));
    }

    public SoundManager Build()
    {
        LogOptions logOptions = new LogOptions();
        logOptions.Outputs = new ILogOutput[] { _output };
        _log = new Log(logOptions);
        _memory = new MemoryManager(new MemoryOptions(), _log.Category("Memory"));
        ResourceOptions resourceOptions = new ResourceOptions();
        resourceOptions.Sources = new IFileSource[] { _files };
        _resources = new ResourceManager(resourceOptions, _log.Category("Resources"), _memory);
        _configuration = new ConfigurationManager(_log.Category("Configuration"));
        _threads = new ThreadManager(_workers, _log.Category("Threads"));
        _sound = new SoundManager(_options, _resources, _configuration, _memory, _threads, _log.Category("Sound"));

        // The ceiling at full scale, as the tests compare samples to the values played.
        _sound.Settings.LimiterCeiling.Set(0f);
        if (_options.OpenDevice && !_sound.IsPulled)
        {
            List<string> problems = GetMessages(LogLevel.Warning);
            Assert.Skip("SDL opened no sound device here: " + string.Join(" ", problems));
        }

        return _sound;
    }

    /// <summary>A mono clip at the mixer's rate holding one value throughout.</summary>
    public SoundClip Constant(int frames, float value = 1)
    {
        float[] samples = new float[frames];
        Array.Fill(samples, value);
        return Sound.CreateClip(samples, 1, AudioFormat.SampleRate);
    }

    /// <summary>A mono clip whose samples count up from 0 in steps of a thousandth, so a place in it can be told by its value.</summary>
    public SoundClip Ramp(int frames)
    {
        float[] samples = new float[frames];
        for (int frame = 0; frame < frames; frame++)
        {
            samples[frame] = frame / 1000f;
        }

        return Sound.CreateClip(samples, 1, AudioFormat.SampleRate);
    }

    /// <summary>A mono sine at the mixer's rate, of a frequency in hertz and a peak.</summary>
    public SoundClip Sine(int frames, double hertz, float peak)
    {
        float[] samples = Tone(frames, hertz, peak);
        return Sound.CreateClip(samples, 1, AudioFormat.SampleRate);
    }

    public static float[] Tone(int frames, double hertz, float peak)
    {
        float[] samples = new float[frames];
        for (int frame = 0; frame < frames; frame++)
        {
            double phase = 2 * Math.PI * hertz * frame / AudioFormat.SampleRate;
            samples[frame] = peak * (float)Math.Sin(phase);
        }

        return samples;
    }

    /// <summary>A mono clip swinging between 1 and -1 every frame, the highest tone there is.</summary>
    public SoundClip Alternating(int frames)
    {
        float[] samples = new float[frames];
        for (int frame = 0; frame < frames; frame++)
        {
            if (frame % 2 == 0)
            {
                samples[frame] = 1;
            }
            else
            {
                samples[frame] = -1;
            }
        }

        return Sound.CreateClip(samples, 1, AudioFormat.SampleRate);
    }

    /// <summary>Mono noise between -<paramref name="peak"/> and <paramref name="peak"/>, the same every time.</summary>
    public SoundClip Noise(int frames, float peak)
    {
        Random random = new Random(7);
        float[] samples = new float[frames];
        for (int frame = 0; frame < frames; frame++)
        {
            samples[frame] = ((random.NextSingle() * 2) - 1) * peak;
        }

        return Sound.CreateClip(samples, 1, AudioFormat.SampleRate);
    }

    /// <summary>Plays the clip once.</summary>
    public VoiceHandle Play(SoundClip clip, AudioBusType bus = AudioBusType.Effects, float left = 1, float right = 1, long startFrame = 0, float cutoff = AudioFormat.NoCutoff)
    {
        VoiceDescription voice = new VoiceDescription(bus);
        voice.Left = left;
        voice.Right = right;
        voice.StartFrame = startFrame;
        voice.Cutoff = cutoff;
        return Sound.Play(clip, in voice);
    }

    /// <summary>The next frames, interleaved stereo.</summary>
    public float[] Render(int frames)
    {
        float[] output = new float[frames * AudioFormat.Channels];
        Sound.Render(output);
        return output;
    }

    /// <summary>The next stretch of time, to the nearest frame.</summary>
    public float[] Render(TimeSpan time)
    {
        double exact = time.TotalSeconds * AudioFormat.SampleRate;
        int frames = (int)Math.Round(exact);
        return Render(frames);
    }

    /// <summary>Updates the manager and gives what it lists as finished.</summary>
    public List<VoiceHandle> TakeFinished()
    {
        Sound.Update();
        List<VoiceHandle> finished = new List<VoiceHandle>();
        ReadOnlySpan<VoiceHandle> ended = Sound.Finished;
        for (int index = 0; index < ended.Length; index++)
        {
            finished.Add(ended[index]);
        }

        return finished;
    }

    /// <summary>The left ear's samples of interleaved stereo.</summary>
    public static float[] LeftOf(float[] stereo)
    {
        float[] left = new float[stereo.Length / 2];
        for (int frame = 0; frame < left.Length; frame++)
        {
            left[frame] = stereo[frame * 2];
        }

        return left;
    }

    /// <summary>The messages the log was given at a level or above, one line each.</summary>
    public List<string> GetMessages(LogLevel level)
    {
        List<string> lines = new List<string>();
        if (_log != null)
        {
            _log.Flush();
        }

        for (int index = 0; index < _output.Count; index++)
        {
            if (_output.GetLevel(index) >= level)
            {
                lines.Add(new string(_output.GetText(index)));
            }
        }

        return lines;
    }

    public void Dispose()
    {
        if (_sound != null)
        {
            _sound.Dispose();
        }

        if (_threads != null)
        {
            _threads.Dispose();
        }

        if (_memory != null)
        {
            MemoryStatistics statistics = new MemoryStatistics();
            _memory.GetStatistics(ref statistics);
            statistics.GetNativeCount(MemoryTagType.Sound).Should().Be(0, "the Sound Manager gives back every clip");
            _memory.Dispose();
        }

        if (_log != null)
        {
            _log.Dispose();
        }
    }

    private bool IsReadyAfterAnUpdate(SoundClip clip)
    {
        Sound.Update();
        return clip.IsReady;
    }
}
