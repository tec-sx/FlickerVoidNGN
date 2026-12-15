using System;
using AwesomeAssertions;
using Straylight.Engine.Managers.Sound;
using Xunit;

namespace Straylight.Framework.Presentation.Audio.Tempo.Tests;

public sealed class TimeStretchTests : IDisposable
{
    private readonly TimeStretchTestsBuilder _builder = new TimeStretchTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Theory]
    [InlineData(0.9)]
    [InlineData(1.25)]
    public void ChangesTheLengthByTheRatioAndKeepsThePitch(double ratio)
    {
        SoundClip clip = _builder.Sine(440, 2);
        SoundClip stretched = _builder.Stretch(clip, ratio);

        stretched.Frames.Should().Be((int)Math.Round(clip.Frames * ratio));
        TimeStretchTestsBuilder.MeasureHertz(stretched, 20000, 48000).Should().BeApproximately(440, 12);
    }

    [Fact]
    public void KeepsTheLoudnessOfTheMiddle()
    {
        SoundClip sine = _builder.Sine(220, 2);
        SoundClip stretched = _builder.Stretch(sine, 1.1);

        TimeStretchTestsBuilder.Peak(stretched, 30000, 20000).Should().BeInRange(0.45f, 0.55f);
    }

    [Fact]
    public void ReturnsTheSameClipForARatioOfOne()
    {
        SoundClip clip = _builder.Sine(440, 1);

        _builder.Stretch(clip, 1).Should().BeSameAs(clip);
    }
}
