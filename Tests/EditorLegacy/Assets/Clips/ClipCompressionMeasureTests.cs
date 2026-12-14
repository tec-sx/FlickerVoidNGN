using FlickerVoid.EditorLegacy.Assets.Clips;
using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Compression;

namespace FlickerVoid.EditorLegacy.Assets.Tests.Clips;

public sealed class ClipCompressionMeasureTests
{
    [Fact]
    public void MeasuresTheSizeAndEachJointsErrorAtEveryFrameWithinThePresetsTolerance()
    {
        RawClip raw = ClipCompressionMeasureTestsBuilder.MakeSwing();
        ClipOptions options = new() { RootMotion = RootMotionMode.None, Compression = CompressionSettings.Crowd };

        ClipCompressionMeasure measure = ClipCompressionMeasure.Measure(raw, options);

        measure.SourceSize.Should().Be(61 * 3 * 40);
        measure.Size.Should().BeLessThan(measure.SourceSize / 4);
        measure.JointErrors.Should().HaveCount(3);
        measure.JointErrors["hand"].Should().HaveCount(61);
        measure.LargestError.Should().BeGreaterThan(0).And.BeLessThanOrEqualTo(0.004f * 1.05f);
        measure.LargestJoint.Should().Be("hand");
    }

    [Fact]
    public void AFinerPresetKeepsTheErrorSmallerAndTakesMoreBytes()
    {
        RawClip raw = ClipCompressionMeasureTestsBuilder.MakeSwing();
        ClipOptions crowd = new() { RootMotion = RootMotionMode.None, Compression = CompressionSettings.Crowd };
        ClipOptions fine = crowd with { Compression = CompressionSettings.Fine };

        ClipCompressionMeasure coarse = ClipCompressionMeasure.Measure(raw, crowd);
        ClipCompressionMeasure close = ClipCompressionMeasure.Measure(raw, fine);

        close.LargestError.Should().BeLessThan(coarse.LargestError);
        close.Size.Should().BeGreaterThan(coarse.Size);
    }

    [Fact]
    public void LeavesTheRootsMotionOutOfTheError()
    {
        RawClip raw = ClipCompressionMeasureTestsBuilder.MakeSwing(walk: 1.5f);
        ClipOptions options = new() { RootMotion = RootMotionMode.Mover, Compression = CompressionSettings.Crowd };

        ClipCompressionMeasure measure = ClipCompressionMeasure.Measure(raw, options);

        measure.LargestError.Should().BeLessThanOrEqualTo(0.004f * 1.05f, "the walk is taken out of the pose and moves the character instead");
    }
}
