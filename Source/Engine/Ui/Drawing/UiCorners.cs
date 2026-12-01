using System.Runtime.InteropServices;

namespace FlickerVoid.Engine.Ui.Drawing;

/// <summary>
/// The corners of a box, top left first and going round: a positive size rounds the corner with that radius, a negative one cuts it
/// straight that far along each side, and zero leaves it square.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct UiCorners(float TopLeft, float TopRight, float BottomRight, float BottomLeft)
{
    public static UiCorners Square { get; } = default;

    public static UiCorners Round(float radius) => new(radius, radius, radius, radius);

    /// <summary>Corners cut straight, each the given distance along its sides.</summary>
    public static UiCorners Cut(float topLeft, float topRight, float bottomRight, float bottomLeft) => new(-topLeft, -topRight, -bottomRight, -bottomLeft);
}
