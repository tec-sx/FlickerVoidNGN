namespace Straylight.Engine.Managers.Sound.Tests;

public sealed class SoundClipLoaderTests : IDisposable
{
    private readonly SoundManagerTestsBuilder _builder = new SoundManagerTestsBuilder();

    public SoundClipLoaderTests()
    {
        _builder.Build();
    }

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ReadsSixteenBitStereo()
    {
        _builder.Files.Add("Sounds/Pair.wav", WavFile.Pcm16(2, 44100, 0.5f, -0.5f, 0.25f, -0.25f));

        SoundClip clip = _builder.Resources.Load<SoundClip>("Sounds/Pair.wav");

        clip.Channels.Should().Be(2);
        clip.SampleRate.Should().Be(44100);
        clip.Frames.Should().Be(2);
        clip.Samples[0].Should().BeApproximately(0.5f, 0.001f);
        clip.Samples[3].Should().BeApproximately(-0.25f, 0.001f);
    }

    [Fact]
    public void ReadsFloats()
    {
        using MemoryStream stream = new MemoryStream();
        using BinaryWriter writer = new BinaryWriter(stream);
        WavFile.WriteHeader(writer, 3, 1, 48000, 32, 8);
        writer.Write(0.75f);
        writer.Write(-0.125f);
        writer.Flush();
        _builder.Files.Add("Floats.wav", stream.ToArray());

        SoundClip clip = _builder.Resources.Load<SoundClip>("Floats.wav");

        clip.Samples.AsSpan().ToArray().Should().Equal(0.75f, -0.125f);
    }

    [Fact]
    public void ReadsEightAndTwentyFourBits()
    {
        using MemoryStream eight = new MemoryStream();
        using BinaryWriter eightWriter = new BinaryWriter(eight);
        WavFile.WriteHeader(eightWriter, 1, 1, 8000, 8, 2);
        eightWriter.Write((byte)128);
        eightWriter.Write((byte)192);
        eightWriter.Flush();
        using MemoryStream twentyFour = new MemoryStream();
        using BinaryWriter twentyFourWriter = new BinaryWriter(twentyFour);
        WavFile.WriteHeader(twentyFourWriter, 1, 1, 48000, 24, 3);
        twentyFourWriter.Write(new byte[] { 0x00, 0x00, 0xC0 });
        twentyFourWriter.Flush();
        _builder.Files.Add("Eight.wav", eight.ToArray());
        _builder.Files.Add("TwentyFour.wav", twentyFour.ToArray());

        SoundClip low = _builder.Resources.Load<SoundClip>("Eight.wav");
        SoundClip high = _builder.Resources.Load<SoundClip>("TwentyFour.wav");

        low.Samples.AsSpan().ToArray().Should().Equal(0, 0.5f);
        high.Samples.AsSpan().ToArray().Should().Equal(-0.5f);
    }

    [Fact]
    public void SkipsChunksItDoesNotKnow()
    {
        byte[] plain = WavFile.Pcm16(1, 48000, 0.5f);
        List<byte> file = new List<byte>();
        file.AddRange(plain.AsSpan(0, 12).ToArray());
        file.AddRange(new byte[] { (byte)'L', (byte)'I', (byte)'S', (byte)'T', 3, 0, 0, 0, 1, 2, 3, 0 });
        file.AddRange(plain.AsSpan(12).ToArray());
        _builder.Files.Add("Listed.wav", file.ToArray());

        SoundClip clip = _builder.Resources.Load<SoundClip>("Listed.wav");

        clip.Frames.Should().Be(1);
    }

    [Fact]
    public void RefusesWhatIsNotAWavFile()
    {
        _builder.Files.Add("Wrong.wav", "OggS and then some more bytes"u8.ToArray());

        bool loaded = _builder.Resources.TryLoad("Wrong.wav", out SoundClip? clip, out string? problem);

        loaded.Should().BeFalse();
        problem.Should().Contain("Not a WAV file");
    }

    [Fact]
    public void DecodesAWholeOggFile()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Clips", "Tone.ogg");
        _builder.Files.Add("Tone.ogg", File.ReadAllBytes(path));

        SoundClip clip = _builder.Resources.Load<SoundClip>("Tone.ogg");

        clip.Channels.Should().Be(2);
        clip.SampleRate.Should().Be(44100);
        clip.Seconds.Should().BeApproximately(0.25, 0.01);
        float loudest = 0;
        Span<float> samples = clip.Samples.AsSpan();
        for (int index = 0; index < samples.Length; index++)
        {
            loudest = MathF.Max(loudest, samples[index]);
        }

        loudest.Should().BeGreaterThan(0.05f);
    }

    [Fact]
    public void KeepsALoadedClipAndPlaysIt()
    {
        _builder.Files.Add("Half.wav", WavFile.Constant(100, 0.5f));

        SoundClip first = _builder.Resources.Load<SoundClip>("Half.wav");
        SoundClip second = _builder.Resources.Load<SoundClip>("Half.wav");
        _builder.Play(first);
        float[] heard = _builder.Render(4);

        second.Should().BeSameAs(first);
        heard[0].Should().BeApproximately(0.5f, 0.001f);
    }

    [Fact]
    public void ReadsAClipAgainOnceItWasDisposed()
    {
        _builder.Files.Add("Half.wav", WavFile.Constant(100, 0.5f));
        SoundClip first = _builder.Resources.Load<SoundClip>("Half.wav");

        first.Dispose();
        SoundClip second = _builder.Resources.Load<SoundClip>("Half.wav");

        first.IsDisposed.Should().BeTrue();
        second.Should().NotBeSameAs(first, "the Resource Manager forgets a clip as it is disposed");
        second.IsDisposed.Should().BeFalse();
        second.Frames.Should().Be(100);
    }

    [Fact]
    public void FreesAClipTheResourceManagerUnloads()
    {
        _builder.Files.Add("Half.wav", WavFile.Constant(100, 0.5f));
        SoundClip clip = _builder.Resources.Load<SoundClip>("Half.wav");

        bool unloaded = _builder.Resources.Unload("Half.wav");

        unloaded.Should().BeTrue();
        clip.IsDisposed.Should().BeTrue();
        clip.Samples.Length.Should().Be(0);
    }
}
