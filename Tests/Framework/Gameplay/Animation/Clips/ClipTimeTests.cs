using Straylight.Framework.Gameplay.Animation.Clips;

namespace Straylight.Framework.Gameplay.Animation.Tests.Clips;

public sealed class ClipTimeTests
{
    private readonly ClipTimeTestsBuilder _builder = new ClipTimeTestsBuilder();

    [Fact]
    public void SendsAnEventAtALoopsEndOnceEachLoop()
    {
        Clip clip = _builder.WithEvent("End", 1).WithEvent("Start", 0).Build();

        float time = _builder.Play(clip, true, 0, 0.25f, 8, out int wraps);

        time.Should().BeApproximately(0, 1e-4f);
        wraps.Should().Be(2);
        _builder.Passed.Count(passed => passed.Name == "End").Should().Be(2);
        _builder.Passed.Count(passed => passed.Name == "Start").Should().Be(2, "the start is passed at the first frame and after the first wrap");
    }

    [Fact]
    public void HoldsAnEventPastTheClipsEndAtItsEnd()
    {
        Clip clip = _builder.WithEvent("Late", 3).WithEvent("Early", -1).Build();

        clip.Events.Select(clipEvent => clipEvent.Time).Should().Equal(0, 1);
        _builder.Play(clip, false, 0, 0.5f, 3, out _);

        _builder.Passed.Select(passed => passed.Name).Should().Equal("Early", "Late");
    }

    [Fact]
    public void CountsTheStartsPassedPlayingALoopBackwards()
    {
        Clip clip = _builder.WithEvent("Step", 0.5f).Build();

        float time = _builder.Play(clip, true, 0.25f, -0.5f, 3, out int wraps);

        time.Should().BeApproximately(0.75f, 1e-4f);
        wraps.Should().Be(-2, "going back from a quarter by a second and a half passes the start twice");
        _builder.Passed.Should().BeEmpty("going backwards passes no events");
    }

    [Fact]
    public void HoldsAClipPlayedOnceAtItsEnds()
    {
        Clip clip = _builder.Build();

        float forward = _builder.Play(clip, false, 0.5f, 0.4f, 3, out int forwardWraps);
        float back = _builder.Play(clip, false, 0.5f, -0.4f, 3, out _);

        forward.Should().Be(1);
        forwardWraps.Should().Be(0);
        back.Should().Be(0);
    }
}
