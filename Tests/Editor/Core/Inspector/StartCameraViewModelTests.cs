using Straylight.Editor.Core.Inspector;

namespace Straylight.Editor.Core.Tests.Inspector;

public sealed class StartCameraViewModelTests
{
    [Fact]
    public void CutHidesTimingAndSwitchingBackToFadeRestoresBothDurations()
    {
        StartCameraViewModelTestsBuilder builder = new StartCameraViewModelTestsBuilder();
        StartCameraViewModel start = builder.Build();
        start.Summary.Should().Be("Cut");
        start.HasDuration.Should().BeFalse();
        start.Transition.Value = "dissolve";
        start.HasDuration.Should().BeTrue();
        start.IsFade.Should().BeFalse();
        start.Transition.Value = "fade";
        start.IsFade.Should().BeTrue();
        start.UsesEase.Should().BeFalse();
        start.Seconds.Value.Should().Be(1.25);
        start.InSeconds!.Value.Should().Be(2);
        start.Advanced.Should().ContainSingle();
    }
}
