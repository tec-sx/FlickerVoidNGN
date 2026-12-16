namespace Straylight.Editor.Viewports;

/// <summary>
/// The viewport's camera keys, as in most 3D tools: Alt and the left button turn the camera, Alt and the middle slide it, Alt and the
/// right come nearer or go back, as the wheel does; without Alt the buttons are the editor's (the left picks).
/// </summary>
public static class CameraGesture
{
    /// <summary>A drag of this many pixels, right or down, comes as near as one notch of the wheel.</summary>
    public const float PixelsPerNotch = 40;

    public static CameraGestureType Choose(bool alt, bool left, bool middle, bool right)
    {
        if (!alt)
        {
            return CameraGestureType.None;
        }

        if (left)
        {
            return CameraGestureType.Orbit;
        }

        if (middle)
        {
            return CameraGestureType.Pan;
        }

        if (right)
        {
            return CameraGestureType.Zoom;
        }

        return CameraGestureType.None;
    }

    public static float GetZoomNotches(float movedX, float movedY)
    {
        return (movedX + movedY) / PixelsPerNotch;
    }
}
