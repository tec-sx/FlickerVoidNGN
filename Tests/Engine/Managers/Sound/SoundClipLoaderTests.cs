using Straylight.Engine.Managers.Sound.Clips;
using Straylight.Engine.Services.Memory;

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
        _builder.Files.Add("Sounds/Pair.wav", WavFile.Pcm16(2, 48000, 0.5f, -0.5f, 0.25f, -0.25f));

        SoundClip clip = _builder.Resources.Load<SoundClip>("Sounds/Pair.wav");

        clip.Channels.Should().Be(2);
        clip.Frames.Should().Be(2);
        clip.Samples[0].Should().BeApproximately(0.5f, 0.001f);
        clip.Samples[3].Should().BeApproximately(-0.25f, 0.001f);
    }

    [Fact]
    public void BringsAFileOfAnotherRateToTheMixersAsItIsRead()
    {
        float[] samples = new float[441 * 2];
        for (int frame = 0; frame < 441; frame++)
        {
            samples[frame * 2] = 0.5f;
            samples[(frame * 2) + 1] = -0.25f;
        }

        _builder.Files.Add("Sounds/Old.wav", WavFile.Pcm16(2, 44100, samples));

        SoundClip clip = _builder.Resources.Load<SoundClip>("Sounds/Old.wav");

        clip.Frames.Should().Be(480);
        clip.Seconds.Should().BeApproximately(0.01, 0.000001);
        clip.Samples[0].Should().BeApproximately(0.5f, 0.001f);
        clip.Samples[959].Should().BeApproximately(-0.25f, 0.001f);
    }

    [Fact]
    public void BringsSamplesOfAnotherRateToTheMixersAsAClipIsMadeOfThem()
    {
        float[] samples = new float[240];
        Array.Fill(samples, 0.5f);

        SoundClip clip = _builder.Sound.CreateClip(samples, 1, 24000);
        _builder.Play(clip);
        float[] heard = _builder.Render(512);

        clip.Frames.Should().Be(480);
        heard[479 * 2].Should().BeApproximately(0.5f, 0.001f);
        heard[480 * 2].Should().Be(0, "it lasts as long as it did");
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
        WavFile.WriteHeader(eightWriter, 1, 1, 48000, 8, 2);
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
        clip.Seconds.Should().BeApproximately(0.25, 0.01);
        float loudest = 0;
        Span<float> samples = clip.Samples.AsSpan();
        for (int index = 0; index < samples.Length; index++)
        {
            loudest = MathF.Max(loudest, samples[index]);
        }

        loudest.Should().BeGreaterThan(0.05f);
    }

    [Theory]
    [InlineData(48000)]
    [InlineData(44100)]
    public void DecodesAnOggFileInTheBackgroundAsItWouldAtOnce(int rate)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Clips", "Tone.ogg");
        byte[] file = File.ReadAllBytes(path);
        int header = file.AsSpan().IndexOf("\u0001vorbis"u8);
        BitConverter.TryWriteBytes(new Span<byte>(file, header + 12, 4), rate);
        OggPage.Seal(file, 0);
        _builder.Files.Add("Tone.ogg", file);
        using SoundManagerTestsBuilder other = new SoundManagerTestsBuilder();
        other.WithWorkers(2).Build();
        other.Files.Add("Tone.ogg", file);

        SoundClip atOnce = _builder.Resources.Load<SoundClip>("Tone.ogg");
        MemoryStatistics before = new MemoryStatistics();
        other.Memory.GetStatistics(ref before);
        SoundClip clip = other.Resources.Load<SoundClip>("Tone.ogg");
        bool ready = SpinWait.SpinUntil(() => clip.IsReady, TimeSpan.FromSeconds(20));

        ready.Should().BeTrue();
        clip.Frames.Should().Be(atOnce.Frames);
        clip.Samples.AsSpan().SequenceEqual(atOnce.Samples.AsSpan()).Should().BeTrue();
        MemoryStatistics after = new MemoryStatistics();
        other.Memory.GetStatistics(ref after);
        int taken = after.GetNativeCount(MemoryTagType.Sound) - before.GetNativeCount(MemoryTagType.Sound);
        taken.Should().Be(1, "the file's bytes and what was decoded at its own rate are given back");
    }

    [Fact]
    public void GivesADamagedOggFileAsItsProblemHoweverItIsDamaged()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Clips", "Tone.ogg");
        byte[] whole = File.ReadAllBytes(path);
        Random random = new Random(20261220);
        int refused = 0;
        for (int round = 0; round < 300; round++)
        {
            byte[] file = (byte[])whole.Clone();
            if (round % 3 == 0)
            {
                int length = random.Next(whole.Length);
                file = whole.AsSpan(0, length).ToArray();
            }
            else
            {
                int changes = 1 + random.Next(8);
                for (int change = 0; change < changes; change++)
                {
                    file[random.Next(file.Length)] = (byte)random.Next(256);
                }
            }

            string name = "Damaged" + round + ".ogg";
            _builder.Files.Add(name, file);
            SoundClip? clip;
            string? problem;
            bool loaded = _builder.Resources.TryLoad<SoundClip>(name, out clip, out problem);
            if (!loaded)
            {
                problem.Should().StartWith(name + ":");
                refused++;
            }
            else
            {
                clip!.Channels.Should().BeInRange(1, 2);
                _builder.Resources.Unload(name);
            }
        }

        refused.Should().BeGreaterThan(50, "a file cut short has no sound to decode");
    }

    [Theory]
    [InlineData(0, 48000, 1000L, 4096L, "channels")]
    [InlineData(9, 48000, 1000L, 4096L, "channels")]
    [InlineData(255, 48000, 1000L, 4096L, "channels")]
    [InlineData(2, 0, 1000L, 4096L, "0 frames a second")]
    [InlineData(2, 2000000000, 1000L, 4096L, "frames a second")]
    [InlineData(2, 48000, -1L, 4096L, "frames")]
    [InlineData(2, 48000, 16777217L, 4096L, "frames")]
    [InlineData(2, 48000, 2000000000L, 1000000000L, "frames")]
    public void RefusesChannelsRatesAndLengthsNoOggFileHolds(int channels, int sampleRate, long frames, long fileBytes, string named)
    {
        string? problem = OggFiller.Check(channels, sampleRate, frames, fileBytes);
        string? whole = OggFiller.Check(2, 44100, 12000, 9000);

        problem.Should().Contain(named);
        whole.Should().BeNull();
    }

    [Fact]
    public void RefusesAnOggFileThatClaimsMoreChannelsThanSoundHas()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Clips", "Tone.ogg");
        byte[] file = File.ReadAllBytes(path);
        int header = file.AsSpan().IndexOf("\u0001vorbis"u8);
        file[header + 11] = 255;
        OggPage.Seal(file, 0);
        _builder.Files.Add("Wide.ogg", file);

        SoundClip? clip;
        string? problem;
        bool loaded = _builder.Resources.TryLoad<SoundClip>("Wide.ogg", out clip, out problem);

        loaded.Should().BeFalse();
        problem.Should().StartWith("Wide.ogg:");
    }

    [Fact]
    public void TakesNoMoreMemoryThanADamagedOggFilesBytesCouldHold()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Clips", "Tone.ogg");
        byte[] file = File.ReadAllBytes(path);
        int last = OggPage.FindLast(file);
        BitConverter.TryWriteBytes(new Span<byte>(file, last + 6, 8), 0x0000_7FFF_FFFF_FFFFL);
        OggPage.Seal(file, last);
        _builder.Files.Add("Long.ogg", file);

        SoundClip? clip;
        string? problem;
        bool loaded = _builder.Resources.TryLoad<SoundClip>("Long.ogg", out clip, out problem);

        loaded.Should().BeFalse("no file of " + file.Length + " bytes holds 140 trillion samples");
        problem.Should().StartWith("Long.ogg:");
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
