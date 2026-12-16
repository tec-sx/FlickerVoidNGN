using Straylight.Editor.Viewports;

namespace Straylight.Editor.Tests.Viewports;

public sealed class CameraGestureTests
{
    [Fact]
    public void TurnsPansAndZoomsOnlyWithAltHeld()
    {
        CameraGesture.Choose(true, true, false, false).Should().Be(CameraGestureType.Orbit);
        CameraGesture.Choose(true, false, true, false).Should().Be(CameraGestureType.Pan);
        CameraGesture.Choose(true, false, false, true).Should().Be(CameraGestureType.Zoom);
    }

    [Fact]
    public void LeavesTheButtonsToTheEditorWithoutAlt()
    {
        CameraGesture.Choose(false, true, false, false).Should().Be(CameraGestureType.None);
        CameraGesture.Choose(false, false, true, false).Should().Be(CameraGestureType.None);
        CameraGesture.Choose(false, false, false, true).Should().Be(CameraGestureType.None);
        CameraGesture.Choose(true, false, false, false).Should().Be(CameraGestureType.None);
    }

    [Fact]
    public void ComesNearerWhenDraggedRightOrDown()
    {
        float nearer = CameraGesture.GetZoomNotches(CameraGesture.PixelsPerNotch, 0);
        float down = CameraGesture.GetZoomNotches(0, CameraGesture.PixelsPerNotch);
        float farther = CameraGesture.GetZoomNotches(-CameraGesture.PixelsPerNotch, 0);

        nearer.Should().BeApproximately(1, 1e-5f);
        down.Should().BeApproximately(1, 1e-5f);
        farther.Should().BeApproximately(-1, 1e-5f);
    }
}
