using Straylight.Engine.Services.Memory;

namespace Straylight.Engine.Managers.Sound.Tests;

public sealed class ClipVoiceTests : IDisposable
{
    private readonly SoundManagerTestsBuilder _builder = new SoundManagerTestsBuilder();

    public ClipVoiceTests()
    {
        _builder.Build();
    }

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void PlaysAMonoClipToBothEars()
    {
        SoundClip clip = _builder.Sound.CreateClip(new float[] { 0.1f, 0.2f }, 1, AudioFormat.SampleRate);
        _builder.Play(clip);

        float[] heard = _builder.Render(4);

        heard.Should().Equal(0.1f, 0.1f, 0.2f, 0.2f, 0, 0, 0, 0);
    }

    [Fact]
    public void KeepsAStereoClipsSides()
    {
        SoundClip clip = _builder.Sound.CreateClip(new float[] { 0.1f, 0.9f, 0.2f, 0.8f }, 2, AudioFormat.SampleRate);
        _builder.Play(clip);

        float[] heard = _builder.Render(2);

        heard.Should().Equal(0.1f, 0.9f, 0.2f, 0.8f);
    }

    [Fact]
    public void LoopsWithoutEnding()
    {
        SoundClip clip = _builder.Sound.CreateClip(new float[] { 0.1f, 0.2f, 0.3f }, 1, AudioFormat.SampleRate);
        VoiceDescription voice = new VoiceDescription(AudioBusType.Effects);
        voice.Loops = true;
        VoiceHandle handle = _builder.Sound.Play(clip, in voice);

        float[] heard = _builder.Render(1000);
        List<VoiceHandle> finished = _builder.TakeFinished();

        heard[6 * 2].Should().Be(0.1f);
        heard[998 * 2].Should().Be(0.3f);
        finished.Should().BeEmpty();
        _builder.Sound.IsPlaying(handle).Should().BeTrue();
    }

    [Fact]
    public void LoopsAPitchedClipAcrossItsSeam()
    {
        SoundClip clip = _builder.Sound.CreateClip(new float[] { 0, 1, 0.5f, 1 }, 1, AudioFormat.SampleRate);
        VoiceDescription voice = new VoiceDescription(AudioBusType.Effects);
        voice.Loops = true;
        voice.Pitch = 0.5f;
        _builder.Sound.Play(clip, in voice);

        float[] heard = SoundManagerTestsBuilder.LeftOf(_builder.Render(10));

        heard.Should().Equal(0, 0.5f, 1, 0.75f, 0.5f, 0.75f, 1, 0.5f, 0, 0.5f);
    }

    [Fact]
    public void PlaysTwiceAsFastAtTwiceThePitch()
    {
        SoundClip clip = _builder.Constant(100);
        VoiceDescription voice = new VoiceDescription(AudioBusType.Effects);
        voice.Pitch = 2;
        _builder.Sound.Play(clip, in voice);

        float[] heard = _builder.Render(256);

        heard[49 * 2].Should().Be(1);
        heard[50 * 2].Should().Be(0);
    }

    [Fact]
    public void GlidesToANewPitchAndBackWithoutAJump()
    {
        SoundClip clip = _builder.Ramp(200_000);
        VoiceHandle voice = _builder.Play(clip, left: 0.0001f, right: 0.0001f);
        _builder.Render(AudioFormat.BlockFrames);

        _builder.Sound.SetPitch(voice, 2);
        float[] rising = SoundManagerTestsBuilder.LeftOf(_builder.Render(AudioFormat.BlockFrames * 40));
        _builder.Sound.SetPitch(voice, 1);
        float[] falling = SoundManagerTestsBuilder.LeftOf(_builder.Render(AudioFormat.BlockFrames * 40));

        // The clip counts up by a thousandth a frame, heard at a ten thousandth: a step of 1e-7 at its own pitch.
        StepsOf(rising)[^1].Should().BeApproximately(2, 0.05f);
        StepsOf(rising).Should().OnlyContain(step => step > 0.9f && step < 2.1f);
        StepsOf(rising)[0].Should().BeLessThan(1.4f, "a pitch is reached over a few blocks, not at once");
        StepsOf(falling)[^1].Should().BeApproximately(1, 0.05f);
        StepsOf(falling).Should().OnlyContain(step => step > 0.9f && step < 2.1f);
    }

    [Fact]
    public void ASourcePlaysOnAtItsOwnPitch()
    {
        CountingSource source = new CountingSource(100_000);
        VoiceDescription description = new VoiceDescription(AudioBusType.Effects);
        VoiceHandle voice = _builder.Sound.Play(source, in description);
        _builder.Render(AudioFormat.BlockFrames);
        int before = source.Calls;

        _builder.Sound.SetPitch(voice, 2);
        _builder.Render(AudioFormat.BlockFrames * 4);

        (source.Calls - before).Should().Be(4);
    }

    [Fact]
    public void PullsASoundSourceABlockAtATime()
    {
        CountingSource source = new CountingSource(600);
        VoiceDescription voice = new VoiceDescription(AudioBusType.Effects);
        VoiceHandle handle = _builder.Sound.Play(source, in voice);

        float[] heard = _builder.Render(1024);
        List<VoiceHandle> finished = _builder.TakeFinished();

        source.Calls.Should().Be(3, "two whole blocks and the one it ended in");
        heard[599 * 2].Should().Be(0.599f);
        heard[600 * 2].Should().Be(0);
        finished.Should().Equal(handle);
    }

    [Fact]
    public void PassesALateSourceOnToWhereItWouldBeWithoutReadingIt()
    {
        PassingSource source = new PassingSource(long.MaxValue, long.MaxValue);
        _builder.Render(10 * AudioFormat.SampleRate);
        VoiceDescription voice = new VoiceDescription(AudioBusType.Effects);
        voice.StartFrame = 256;
        voice.CatchUp = true;
        _builder.Sound.Play(source, in voice);

        float[] heard = _builder.Render(256);

        heard[0].Should().BeApproximately(0.244f, 0.0001f, "it was put 479,744 frames ago, and gives its frame numbers in thousandths, starting over every 500");
        source.Skips.Should().Be(1);
        source.Reads.Should().Be(1, "what it missed was passed by a sum, and only the block heard was read");
    }

    [Fact]
    public void GoesOnPassingASourceInTheNextBlockWhenItPassesOnlySoMuchInOne()
    {
        PassingSource source = new PassingSource(long.MaxValue, 1000);
        _builder.Render(3072);
        VoiceDescription voice = new VoiceDescription(AudioBusType.Effects);
        voice.StartFrame = 72;
        voice.CatchUp = true;
        _builder.Sound.Play(source, in voice);

        float[] passing = _builder.Render(768);
        float[] heard = _builder.Render(256);

        passing.Should().OnlyContain(sample => sample == 0, "three blocks went by while it passed 1,000 frames in each");
        source.Skips.Should().Be(4);
        heard[0].Should().BeApproximately(0.268f, 0.0001f, "3,000 frames late, and 768 more went by meanwhile");
    }

    [Fact]
    public void EndsALateSourceThatEndedInWhatItMissed()
    {
        PassingSource source = new PassingSource(2000, long.MaxValue);
        _builder.Render(4096);
        VoiceDescription voice = new VoiceDescription(AudioBusType.Effects);
        voice.StartFrame = 96;
        voice.CatchUp = true;
        VoiceHandle handle = _builder.Sound.Play(source, in voice);

        float[] heard = _builder.Render(512);
        List<VoiceHandle> finished = _builder.TakeFinished();

        heard.Should().OnlyContain(sample => sample == 0);
        finished.Should().Equal(handle);
        source.Reads.Should().Be(0);
    }

    [Fact]
    public void EndsTheVoiceOfASourceThatThrowsAndLogsIt()
    {
        ThrowingSource source = new ThrowingSource();
        VoiceDescription voice = new VoiceDescription(AudioBusType.Effects);
        VoiceHandle handle = _builder.Sound.Play(source, in voice);

        _builder.Render(256);
        List<VoiceHandle> finished = _builder.TakeFinished();

        finished.Should().Equal(handle);
        _builder.GetMessages(Microsoft.Extensions.Logging.LogLevel.Error).Should().ContainSingle()
            .Which.Should().Contain("A sound source failed");
    }

    [Fact]
    public void KeepsADisposedClipUntilItsLastVoiceEnds()
    {
        MemoryStatistics statistics = new MemoryStatistics();
        _builder.Memory.GetStatistics(ref statistics);
        int before = statistics.GetNativeCount(MemoryTagType.Sound);
        SoundClip clip = _builder.Constant(1000, 0.5f);
        _builder.Play(clip);
        _builder.Render(256);

        clip.Dispose();
        float[] heard = _builder.Render(256);
        bool keptWhilePlaying = !clip.Samples.IsEmpty;
        _builder.Render(1024);
        _builder.Sound.Update();

        keptWhilePlaying.Should().BeTrue();
        heard[0].Should().Be(0.5f);
        clip.Samples.IsEmpty.Should().BeTrue("the clip was freed at the Update that told of its last voice's end");
        _builder.Memory.GetStatistics(ref statistics);
        statistics.GetNativeCount(MemoryTagType.Sound).Should().Be(before, "Steam Audio's own blocks are counted under Sound too");
    }

    [Fact]
    public void AClipASourceReadsIsFreedOnceItsVoiceHasEnded()
    {
        SoundClip clip = _builder.Constant(1000, 0.5f);
        ClipSource source = new ClipSource(clip);
        VoiceDescription voice = new VoiceDescription(AudioBusType.Effects);
        _builder.Sound.Play(source, in voice);
        _builder.Render(256);

        clip.Dispose();
        bool keptWhilePlaying = !clip.Samples.IsEmpty;
        float[] heard = _builder.Render(1024);
        _builder.TakeFinished();
        VoiceHandle refused = _builder.Sound.Play(source, in voice);

        keptWhilePlaying.Should().BeTrue();
        heard[0].Should().Be(0.5f);
        clip.Samples.IsEmpty.Should().BeTrue();
        refused.IsNone.Should().BeTrue("its clip is disposed");
    }

    [Fact]
    public void AChangedFilesClipIsFreedOnceNoVoicePlaysIt()
    {
        _builder.Files.Add("Step.wav", WavFile.Pcm16(1, 48000, new float[1000]));
        _builder.Files.Add("Door.wav", WavFile.Pcm16(1, 48000, new float[1000]));
        SoundClip playing = _builder.Resources.Load<SoundClip>("Step.wav");
        SoundClip idle = _builder.Resources.Load<SoundClip>("Door.wav");
        _builder.Play(playing);
        _builder.Render(256);

        _builder.Files.Add("Step.wav", WavFile.Pcm16(1, 48000, new float[500]));
        _builder.Resources.NotifyChanged("Step.wav");
        _builder.Resources.NotifyChanged("Door.wav");
        _builder.Resources.DeliverChanges();
        bool idleFreed = idle.Samples.IsEmpty;
        bool playingKept = !playing.Samples.IsEmpty;
        _builder.Render(1024);
        _builder.TakeFinished();
        SoundClip next = _builder.Resources.Load<SoundClip>("Step.wav");

        idleFreed.Should().BeTrue();
        playingKept.Should().BeTrue();
        playing.Samples.IsEmpty.Should().BeTrue();
        next.Frames.Should().Be(500);
    }

    /// <summary>Reads a clip from its start to its end, once.</summary>
    /// <summary>How many of a <see cref="SoundManagerTestsBuilder.Ramp"/>'s frames each frame heard moved on, at the gain it was played.</summary>
    private static float[] StepsOf(float[] heard)
    {
        float[] steps = new float[heard.Length - 1];
        for (int frame = 0; frame < steps.Length; frame++)
        {
            steps[frame] = (heard[frame + 1] - heard[frame]) * 10_000_000;
        }

        return steps;
    }

    private sealed class ClipSource : ISoundSource
    {
        private int _position;

        public ClipSource(SoundClip clip)
        {
            Clip = clip;
        }

        public SoundClip? Clip { get; }

        public int Read(Span<float> stereo)
        {
            ReadOnlySpan<float> samples = Clip!.Samples.AsSpan();
            int frames = Math.Min(stereo.Length / 2, samples.Length - _position);
            for (int frame = 0; frame < frames; frame++)
            {
                stereo[frame * 2] = samples[_position + frame];
                stereo[(frame * 2) + 1] = samples[_position + frame];
            }

            _position += frames;
            return frames;
        }

        public long Skip(long frames)
        {
            _position += (int)frames;
            return frames;
        }
    }

    /// <summary>Gives its frame numbers in thousandths to both ears until it has given its length, counting the calls.</summary>
    private sealed class CountingSource : ISoundSource
    {
        private readonly int _length;
        private int _given;

        public CountingSource(int length)
        {
            _length = length;
        }

        public int Calls { get; private set; }

        public SoundClip? Clip => null;

        public int Read(Span<float> stereo)
        {
            Calls++;
            int frames = Math.Min(stereo.Length / 2, _length - _given);
            for (int frame = 0; frame < frames; frame++)
            {
                float value = (_given + frame) / 1000f;
                stereo[frame * 2] = value;
                stereo[(frame * 2) + 1] = value;
            }

            _given += frames;
            return frames;
        }

        public long Skip(long frames)
        {
            long passed = Math.Min(frames, _length - _given);
            _given += (int)passed;
            return passed;
        }
    }

    /// <summary>
    /// Gives its frame numbers in thousandths, starting over every 500, until it has given its length, and passes at most so many
    /// frames in one call, counting the calls of each kind.
    /// </summary>
    private sealed class PassingSource : ISoundSource
    {
        private readonly long _length;
        private readonly long _mostPassed;
        private long _given;

        public PassingSource(long length, long mostPassed)
        {
            _length = length;
            _mostPassed = mostPassed;
        }

        public int Reads { get; private set; }

        public int Skips { get; private set; }

        public SoundClip? Clip => null;

        public int Read(Span<float> stereo)
        {
            Reads++;
            int frames = (int)Math.Min(stereo.Length / 2, _length - _given);
            for (int frame = 0; frame < frames; frame++)
            {
                float value = ((_given + frame) % 500) / 1000f;
                stereo[frame * 2] = value;
                stereo[(frame * 2) + 1] = value;
            }

            _given += frames;
            return frames;
        }

        public long Skip(long frames)
        {
            Skips++;
            long left = _length - _given;
            long most = Math.Min(left, _mostPassed);
            long passed = Math.Min(frames, most);
            _given += passed;
            return passed;
        }
    }

    private sealed class ThrowingSource : ISoundSource
    {
        public SoundClip? Clip => null;

        public int Read(Span<float> stereo)
        {
            throw new InvalidOperationException("A test source that fails.");
        }

        public long Skip(long frames)
        {
            throw new InvalidOperationException("A test source that fails.");
        }
    }
}
