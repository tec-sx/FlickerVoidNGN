using System.Numerics;
using System.Runtime.InteropServices;

namespace FlickerVoid.Engine.Ui.Drawing;

/// <summary>
/// Where a group of quads stands in the window: a transform from their space to the window's pixels (turning, skewing, mirroring,
/// scaling and moving them), their opacity, and the clip they are cut to, in window pixels. Changing a placement moves its quads
/// without writing them again.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct UiPlacement(Matrix3x2 Transform, float Opacity = 1, UiClip Clip = UiClip.None, UiRect ClipRect = default)
{
    /// <summary>Quads at window pixels, unclipped and opaque.</summary>
    public static UiPlacement Identity { get; } = new(Matrix3x2.Identity);

    /// <summary>The bytes of one placement in the shader's buffer.</summary>
    public const int Size = 48;

    public static UiPlacement At(Vector2 translation) => new(Matrix3x2.CreateTranslation(translation));
}
