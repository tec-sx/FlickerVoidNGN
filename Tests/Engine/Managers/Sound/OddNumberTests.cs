using System.Numerics;

using Microsoft.Extensions.Logging;

namespace Straylight.Engine.Managers.Sound.Tests;

/// <summary>A number that is not finite, at the Sound Manager's doors and inside the mix.</summary>
public sealed class OddNumberTests : IDisposable
{
    private readonly SoundManagerTestsBuilder _builder = new SoundManagerTestsBuilder();

    public OddNumberTests()
    {
        _builder.Build();
    }

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Theory]
    [InlineData("voice left")]
    [InlineData("voice right")]
    [InlineData("voice cutoff")]
    [InlineData("voice cutoff below 0")]
    [InlineData("pitch")]
    [InlineData("pitch of 0")]
    [InlineData("direction")]
    [InlineData("direction gain")]
    [InlineData("bus gain")]
    [InlineData("bus cutoff")]
    [InlineData("bus cutoff below 0")]
    [InlineData("reverb wet")]
    [InlineData("reverb size")]
    [InlineData("reverb damping")]
    public void RefusesACallWithANumberTheMixCannotTake(string call)
    {
        SoundManager sound = _builder.Sound;
        sound.SetReverb(0.5f, 0.5f, 0.5f);
        SoundClip clip = _builder.Constant(1000, 0.25f);
        VoiceDescription description = new VoiceDescription(AudioBusType.Effects);
        description.Loops = true;
        description.Spatial = call.StartsWith("direction", StringComparison.Ordinal);
        VoiceHandle voice = sound.Play(clip, in description);
        _builder.Render(1024);

        switch (call)
        {
            case "voice left":
                sound.SetVoice(voice, float.NaN, 1);
                break;
            case "voice right":
                sound.SetVoice(voice, 1, float.PositiveInfinity);
                break;
            case "voice cutoff":
                sound.SetVoice(voice, 1, 1, float.NaN);
                break;
            case "voice cutoff below 0":
                sound.SetVoice(voice, 1, 1, -200);
                break;
            case "pitch":
                sound.SetPitch(voice, float.NaN);
                break;
            case "pitch of 0":
                sound.SetPitch(voice, 0);
                break;
            case "direction":
                sound.SetDirection(voice, new Vector3(0, float.NaN, -1), 1);
                break;
            case "direction gain":
                sound.SetDirection(voice, new Vector3(0, 0, -1), float.NegativeInfinity);
                break;
            case "bus gain":
                sound.SetBus(AudioBusType.Effects, float.NaN);
                break;
            case "bus cutoff":
                sound.SetBus(AudioBusType.Effects, 1, float.NaN);
                break;
            case "bus cutoff below 0":
                sound.SetBus(AudioBusType.Effects, 1, -200);
                break;
            case "reverb wet":
                sound.SetReverb(float.NaN, 0.5f, 0.5f);
                break;
            case "reverb size":
                sound.SetReverb(0.5f, float.PositiveInfinity, 0.5f);
                break;
            default:
                sound.SetReverb(0.5f, 0.5f, float.NaN);
                break;
        }

        float[] heard = _builder.Render(AudioFormat.SampleRate);
        sound.Update();

        heard.Should().OnlyContain(sample => float.IsFinite(sample));
        heard.Should().Contain(sample => sample != 0, "the voice plays on as it did");
        _builder.GetMessages(LogLevel.Warning).Should().ContainSingle().Which.Should().Contain("refused");
        _builder.GetMessages(LogLevel.Error).Should().BeEmpty("nothing reached the mix");
    }

    [Theory]
    [InlineData("left")]
    [InlineData("right")]
    [InlineData("cutoff")]
    [InlineData("cutoff below 0")]
    [InlineData("pitch")]
    [InlineData("pitch of 0")]
    [InlineData("pitch below 0")]
    public void GivesNoVoiceForANumberTheMixCannotTake(string which)
    {
        SoundClip clip = _builder.Constant(1000, 0.25f);
        VoiceDescription description = new VoiceDescription(AudioBusType.Effects);
        switch (which)
        {
            case "left":
                description.Left = float.NaN;
                break;
            case "right":
                description.Right = float.NegativeInfinity;
                break;
            case "cutoff":
                description.Cutoff = float.NaN;
                break;
            case "cutoff below 0":
                description.Cutoff = -1;
                break;
            case "pitch":
                description.Pitch = float.NaN;
                break;
            case "pitch of 0":
                description.Pitch = 0;
                break;
            default:
                description.Pitch = -2;
                break;
        }

        VoiceHandle voice = _builder.Sound.Play(clip, in description);
        float[] heard = _builder.Render(1024);
        _builder.Sound.Update();

        voice.IsNone.Should().BeTrue();
        _builder.Sound.VoicesPlaying.Should().Be(0);
        heard.Should().OnlyContain(sample => sample == 0);
        _builder.GetMessages(LogLevel.Warning).Should().ContainSingle().Which.Should().Contain("Play");
    }

    [Fact]
    public void GivesNoVoiceForASourceWithAGainThatIsNotFinite()
    {
        OddSource source = new OddSource(float.NaN, 0);
        VoiceDescription description = new VoiceDescription(AudioBusType.Music);
        description.Left = float.NaN;

        VoiceHandle voice = _builder.Sound.Play(source, in description);

        voice.IsNone.Should().BeTrue();
        _builder.Sound.VoicesPlaying.Should().Be(0);
    }

    [Fact]
    public void GivesNoVoiceForADisposedClipAndSaysSo()
    {
        SoundClip clip = _builder.Constant(10);
        clip.Dispose();

        VoiceHandle voice = _builder.Play(clip);
        _builder.Sound.Update();

        voice.IsNone.Should().BeTrue();
        _builder.Sound.VoicesPlaying.Should().Be(0);
        _builder.GetMessages(LogLevel.Warning).Should().ContainSingle().Which.Should().Contain("disposed clip");
    }

    [Fact]
    public void SaysOnceOfRefusedCallsUntilAFramePassesWithoutOne()
    {
        SoundManager sound = _builder.Sound;
        for (int frame = 0; frame < 3; frame++)
        {
            sound.SetBus(AudioBusType.Music, float.NaN);
            sound.SetReverb(float.NaN, 0, 0);
            sound.Update();
        }

        int first = _builder.GetMessages(LogLevel.Warning).Count;
        sound.Update();
        sound.SetBus(AudioBusType.Music, float.NaN);
        sound.Update();

        first.Should().Be(1);
        List<string> told = _builder.GetMessages(LogLevel.Warning);
        told.Should().HaveCount(2);
        told[0].Should().Be("2 sound calls were refused; the first was SetBus, given a number that is not finite or a cutoff below 0.");
    }

    [Fact]
    public void KeepsABussGainWhenTheNextIsRefused()
    {
        SoundClip clip = _builder.Constant(4000, 0.5f);
        _builder.Sound.SetBus(AudioBusType.Effects, 0.5f);
        _builder.Play(clip);
        _builder.Render(512);
        _builder.Sound.SetBus(AudioBusType.Effects, float.NaN);
        _builder.Sound.Settings.Effects.Set(1f);

        float[] heard = _builder.Render(512);

        heard[1000].Should().Be(0.25f);
    }

    [Theory]
    [InlineData(float.NaN, false)]
    [InlineData(float.PositiveInfinity, false)]
    [InlineData(float.NegativeInfinity, false)]
    [InlineData(float.NaN, true)]
    public void SilencesABlockHoldingASampleThatIsNotFiniteAndStartsAgainFromSilence(float odd, bool spatial)
    {
        SoundManager sound = _builder.Sound;
        sound.SetReverb(1, 1, 0);
        sound.SetBus(AudioBusType.Effects, 1, 4000);
        OddSource source = new OddSource(odd, 0.25f);
        VoiceDescription description = new VoiceDescription(AudioBusType.Effects);
        description.Cutoff = 3000;
        description.Spatial = spatial;
        sound.Play(source, in description);

        float[] block = _builder.Render(AudioFormat.BlockFrames);
        float[] after = _builder.Render(AudioFormat.SampleRate);
        sound.Update();
        sound.Update();

        block.Should().OnlyContain(sample => sample == 0, "a block with such a sample is silence");
        after.Should().OnlyContain(sample => float.IsFinite(sample));
        after.Should().Contain(sample => sample != 0, "the source is heard again from the next block");
        List<string> errors = _builder.GetMessages(LogLevel.Error);
        errors.Should().ContainSingle().Which.Should().Contain("not finite");
    }

    [Fact]
    public void ALoadedFloatFileHoldsSilenceWhereItsSamplesAreNotFinite()
    {
        using MemoryStream stream = new MemoryStream();
        using BinaryWriter writer = new BinaryWriter(stream);
        WavFile.WriteHeader(writer, 3, 1, 48000, 32, 20);
        writer.Write(0.5f);
        writer.Write(float.NaN);
        writer.Write(float.PositiveInfinity);
        writer.Write(float.NegativeInfinity);
        writer.Write(3f);
        writer.Flush();
        _builder.Files.Add("Odd.wav", stream.ToArray());

        SoundClip clip = _builder.Resources.Load<SoundClip>("Odd.wav");

        clip.Samples.AsSpan().ToArray().Should().Equal(0.5f, 0, 0, 0, 1);
    }

    [Theory]
    [InlineData("audio.Master NaN")]
    [InlineData("audio.Master Infinity")]
    [InlineData("audio.Music 7")]
    [InlineData("audio.Effects -1")]
    [InlineData("audio.LimiterInput NaN")]
    [InlineData("audio.LimiterInput 30")]
    [InlineData("audio.LimiterCeiling NaN")]
    [InlineData("audio.LimiterCeiling 1")]
    public void TheAudioVariablesRefuseANumberOutsideTheirRange(string line)
    {
        SoundClip clip = _builder.Constant(4000, 0.5f);
        _builder.Play(clip);

        string answer = _builder.Configuration.Execute(line);
        float[] heard = _builder.Render(1024);

        answer.Should().Contain("is not");
        heard.Should().OnlyContain(sample => sample == 0.5f);
    }

    /// <summary>Hands out one odd sample in its first block, then a steady value for ever.</summary>
    private sealed class OddSource : ISoundSource
    {
        private readonly float _odd;
        private readonly float _value;
        private bool _given;

        public OddSource(float odd, float value)
        {
            _odd = odd;
            _value = value;
        }

        public SoundClip? Clip => null;

        public int Read(Span<float> stereo)
        {
            stereo.Fill(_value);
            if (!_given)
            {
                stereo[100] = _odd;
                _given = true;
            }

            return stereo.Length / 2;
        }

        public long Skip(long frames)
        {
            return frames;
        }
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    [InlineData(-2f)]
    public void StopsAVoiceAtOnceWhenTheFadeIsNoTime(float fadeSeconds)
    {
        SoundManager sound = _builder.Sound;
        SoundClip clip = _builder.Constant(1000, 0.25f);
        VoiceDescription description = new VoiceDescription(AudioBusType.Effects);
        description.Loops = true;
        VoiceHandle voice = sound.Play(clip, in description);
        _builder.Render(1024);

        sound.Stop(voice, fadeSeconds);
        _builder.Render(1024);
        float[] heard = _builder.Render(1024);
        sound.Update();

        heard.Should().OnlyContain(sample => sample == 0, "a fade that is no time ends the voice at once");
        sound.IsPlaying(voice).Should().BeFalse();
        _builder.GetMessages(LogLevel.Warning).Should().ContainSingle().Which.Should().Contain("Stop");
    }

    [Fact]
    public void AClipMadeOfSamplesThatAreNotFiniteHoldsSilenceInTheirPlace()
    {
        SoundManager sound = _builder.Sound;
        float[] samples = new float[2000];
        Array.Fill(samples, 0.25f);
        samples[3] = float.NaN;
        samples[900] = float.PositiveInfinity;
        samples[1999] = float.NegativeInfinity;
        SoundClip clip = sound.CreateClip(samples, 1, AudioFormat.SampleRate);
        VoiceDescription description = new VoiceDescription(AudioBusType.Effects);

        sound.Play(clip, in description);
        float[] heard = _builder.Render(4096);
        sound.Update();

        heard.Should().OnlyContain(sample => float.IsFinite(sample));
        heard.Should().Contain(sample => sample != 0);
        _builder.GetMessages(LogLevel.Error).Should().BeEmpty("the mixer had no block to silence");
        samples[3].Should().Be(float.NaN, "the caller's own samples are left as they were");
    }
}
