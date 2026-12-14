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
    public void StretchesAClipOfHalfTheRateToTwiceTheFrames()
    {
        SoundClip clip = _builder.Sound.CreateClip(new float[] { 0, 1, 0, 1 }, 1, AudioFormat.SampleRate / 2);
        _builder.Play(clip);

        float[] heard = _builder.Render(16);

        heard[2].Should().BeApproximately(0.5f, 0.0001f);
        heard[7 * 2].Should().Be(1);
        heard[8 * 2].Should().Be(0, "four frames at half the rate are eight at the mixer's");
    }

    [Fact]
    public void LoopsAPitchedClipAcrossItsSeam()
    {
        SoundClip clip = _builder.Sound.CreateClip(new float[] { 0, 1, 0.5f, 1 }, 1, AudioFormat.SampleRate / 2);
        VoiceDescription voice = new VoiceDescription(AudioBusType.Effects);
        voice.Loops = true;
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
        MemoryStatistics statistics = new MemoryStatistics();
        _builder.Memory.GetStatistics(ref statistics);
        statistics.GetNativeCount(MemoryTagType.Sound).Should().Be(0);
    }

    [Fact]
    public void RefusesToPlayADisposedClip()
    {
        SoundClip clip = _builder.Constant(10);
        clip.Dispose();

        Action play = () => _builder.Play(clip);

        play.Should().Throw<ObjectDisposedException>();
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
    }

    private sealed class ThrowingSource : ISoundSource
    {
        public int Read(Span<float> stereo)
        {
            throw new InvalidOperationException("A test source that fails.");
        }
    }
}
