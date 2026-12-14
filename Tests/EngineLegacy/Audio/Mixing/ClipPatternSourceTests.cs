using FlickerVoid.EngineLegacy.Audio.Mixing;

namespace FlickerVoid.EngineLegacy.Audio.Tests.Mixing;

public sealed class ClipPatternSourceTests
{
    private const int Declick = 10;

    [Fact]
    public void SoundsOnlyOnItsStretchOfTheRegionOnEveryPass()
    {
        SoundClip clip = MixerTestsBuilder.Constant(1000);
        ClipPatternSource source = new(clip, new ClipPattern(Length: 400, From: 100, To: 300, Period: 1000), Declick);
        float[] heard = new float[800 * 2];

        int read = source.Read(heard);

        read.Should().Be(800);
        heard[50 * 2].Should().Be(0);
        heard[150 * 2].Should().Be(1);
        heard[350 * 2].Should().Be(0);
        heard[550 * 2].Should().Be(1, "the region starts over after 400 frames");
    }

    [Fact]
    public void StartsItsFileOverEveryPeriodWithinTheStretch()
    {
        SoundClip ramp = MixerTestsBuilder.Ramp(100);
        ClipPatternSource source = new(ramp, new ClipPattern(Length: 0, From: 0, To: 1000, Period: 150), Declick);
        float[] heard = new float[200 * 2];

        source.Read(heard);

        heard[90 * 2].Should().BeApproximately(0.09f, 0.0001f);
        heard[120 * 2].Should().Be(0, "the file is shorter than its period");
        heard[160 * 2].Should().BeApproximately(0.01f, 0.0001f);
    }

    [Fact]
    public void LoopsSeamlesslyWhenItFillsTheRegionAndItsFileDividesIt()
    {
        SoundClip constant = MixerTestsBuilder.Constant(100);
        ClipPatternSource source = new(constant, new ClipPattern(Length: 200, From: 0, To: 200, Period: 100), Declick);
        float[] heard = new float[220 * 2];

        source.Read(heard);

        heard[199 * 2].Should().Be(1, "the file goes on across the region's end");
        heard[200 * 2].Should().Be(1);
    }

    [Fact]
    public void FadesOutWhereTheRegionCutsItsFile()
    {
        SoundClip constant = MixerTestsBuilder.Constant(1000);
        ClipPatternSource source = new(constant, new ClipPattern(Length: 300, From: 0, To: 300, Period: 1000), Declick);
        float[] heard = new float[310 * 2];

        source.Read(heard);

        heard[290 * 2].Should().Be(1);
        heard[295 * 2].Should().BeApproximately(0.5f, 0.0001f);
        heard[300 * 2].Should().Be(1, "the next pass starts the file from its beginning");
    }

    [Fact]
    public void FadesInWhereItStartsPartWayIntoItsFile()
    {
        SoundClip constant = MixerTestsBuilder.Constant(1000);
        ClipPatternSource source = new(constant, new ClipPattern(Length: 0, From: 100, To: 1000, Period: 1000, Offset: 500), Declick);
        float[] heard = new float[120 * 2];

        source.Read(heard);

        heard[100 * 2].Should().Be(0);
        heard[105 * 2].Should().BeApproximately(0.5f, 0.0001f);
        heard[115 * 2].Should().Be(1);
    }

    [Fact]
    public void BeginsWhereTheVoiceEntersTheRegion()
    {
        SoundClip ramp = MixerTestsBuilder.Ramp(1000);
        ClipPatternSource source = new(ramp, new ClipPattern(Length: 400, From: 0, To: 400, Period: 1000, Start: 250), Declick);
        float[] heard = new float[4];

        source.Read(heard);

        heard[0].Should().BeApproximately(0.25f, 0.0001f);
    }
}
