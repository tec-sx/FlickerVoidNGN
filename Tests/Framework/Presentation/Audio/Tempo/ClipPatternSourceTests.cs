namespace Straylight.Framework.Presentation.Audio.Tempo.Tests;

public sealed class ClipPatternSourceTests : IDisposable
{
    private readonly ClipPatternSourceTestsBuilder _builder = new ClipPatternSourceTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void SoundsOnlyOnItsStretchOfTheRegionOnEveryPass()
    {
        ClipPatternSource source = _builder.Constant(1000, new ClipPattern(400, 100, 300, 1000, 0, 0));
        int read;
        float[] heard = ClipPatternSourceTestsBuilder.Read(source, 800, out read);

        read.Should().Be(800);
        heard[50].Should().Be(0);
        heard[150].Should().Be(1);
        heard[350].Should().Be(0);
        heard[550].Should().Be(1, "the region starts over after 400 frames");
    }

    [Fact]
    public void StartsItsFileOverEveryPeriodWithinTheStretch()
    {
        ClipPatternSource source = _builder.Ramp(100, new ClipPattern(0, 0, 1000, 150, 0, 0));
        int read;
        float[] heard = ClipPatternSourceTestsBuilder.Read(source, 200, out read);

        heard[90].Should().BeApproximately(0.09f, 0.0001f);
        heard[120].Should().Be(0, "the file is shorter than its period");
        heard[160].Should().BeApproximately(0.01f, 0.0001f);
    }

    [Fact]
    public void LoopsSeamlesslyWhenItFillsTheRegionAndItsFileDividesIt()
    {
        ClipPatternSource source = _builder.Constant(100, new ClipPattern(200, 0, 200, 100, 0, 0));
        int read;
        float[] heard = ClipPatternSourceTestsBuilder.Read(source, 220, out read);

        heard[199].Should().Be(1, "the file goes on across the region's end");
        heard[200].Should().Be(1);
    }

    [Fact]
    public void FadesOutWhereTheRegionCutsItsFile()
    {
        ClipPatternSource source = _builder.Constant(1000, new ClipPattern(300, 0, 300, 1000, 0, 0));
        int read;
        float[] heard = ClipPatternSourceTestsBuilder.Read(source, 310, out read);

        heard[290].Should().Be(1);
        heard[295].Should().BeApproximately(0.5f, 0.0001f);
        heard[300].Should().Be(1, "the next pass starts the file from its beginning");
    }

    [Fact]
    public void FadesInWhereItStartsPartWayIntoItsFile()
    {
        ClipPatternSource source = _builder.Constant(1000, new ClipPattern(0, 100, 1000, 1000, 500, 0));
        int read;
        float[] heard = ClipPatternSourceTestsBuilder.Read(source, 120, out read);

        heard[100].Should().Be(0);
        heard[105].Should().BeApproximately(0.5f, 0.0001f);
        heard[115].Should().Be(1);
    }

    [Fact]
    public void BeginsWhereTheVoiceEntersTheRegion()
    {
        ClipPatternSource source = _builder.Ramp(1000, new ClipPattern(400, 0, 400, 1000, 0, 250));
        int read;
        float[] heard = ClipPatternSourceTestsBuilder.Read(source, 2, out read);

        heard[0].Should().BeApproximately(0.25f, 0.0001f);
    }

    [Fact]
    public void HasTheSamplesItStartsWithMade()
    {
        SlowClip slow = new SlowClip(100_000);
        ClipPatternSource source = _builder.Over(slow, new ClipPattern(90_000, 1_000, 90_000, 50_000, 7_000, 24_000));
        int read;
        int before = slow.Made;
        float[] heard = ClipPatternSourceTestsBuilder.Read(source, 1000, out read);

        before.Should().BeInRange(31_000, 40_000, "it starts 23,000 frames into its stretch, 7,000 into the file");
        heard.Should().OnlyContain(sample => sample == 0.5f);
    }

    [Fact]
    public void PassesFramesOnByASumAsIfItHadPlayedThem()
    {
        ClipPattern pattern = new ClipPattern(400, 100, 300, 1000, 0, 0);
        ClipPatternSource passed = _builder.Ramp(1000, pattern);
        ClipPatternSource played = _builder.Ramp(1000, pattern);
        int read;

        long skipped = passed.Skip(100_150);
        ClipPatternSourceTestsBuilder.Read(played, 100_150, out read);
        float[] after = ClipPatternSourceTestsBuilder.Read(passed, 300, out read);
        float[] expected = ClipPatternSourceTestsBuilder.Read(played, 300, out read);

        skipped.Should().Be(100_150, "a pattern goes round for ever, so it passes whatever it is asked");
        after.Should().Equal(expected);
        after[0].Should().BeApproximately(0.05f, 0.0001f, "150 frames into the region is 50 into its stretch of the file");
    }
}
