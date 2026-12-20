using System.Numerics;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Gizmos;

namespace Straylight.Editor.Core.Tests.Gizmos;

/// <summary>
/// Starts Blender's G, R or S on a pivot at the origin, seen from the front by a camera 10 m away down the Z axis in an 800x600
/// viewport, so the pivot sits in the middle of the view and X runs right, Y up.
/// </summary>
internal sealed class ModalTransformTestsBuilder
{
    public const int Width = 800;
    public const int Height = 600;

    public static readonly Vector2 Middle = new Vector2(400, 300);

    public ModalTransformTestsBuilder()
    {
        Camera.LookAt(Vector3.Zero, 0, 0, 10);
    }

    public EditorCamera Camera { get; } = new EditorCamera();

    /// <summary>The local orientation's turn, the active entity's own.</summary>
    public Quaternion Local { get; set; } = Quaternion.Identity;

    /// <summary>The mouse when the transform starts.</summary>
    public Vector2 Mouse { get; set; } = Middle;

    public ModalTransform Start(GizmoMode mode)
    {
        return new ModalTransform(Camera, Width, Height, Vector3.Zero, Local, false, mode, Mouse);
    }

    /// <summary>Where a point ends after the transform's change for its orientation.</summary>
    public static Vector3 Moved(ModalTransform transform, Vector3 point)
    {
        Matrix4x4 change = transform.GetChange(transform.Basis);
        return Vector3.Transform(point, change);
    }

    public static void Type(ModalTransform transform, string text)
    {
        for (int index = 0; index < text.Length; index++)
        {
            transform.TypeKey(ToKey(text[index]));
        }
    }

    private static ViewportKey ToKey(char letter)
    {
        switch (letter)
        {
            case '.':
                return ViewportKey.Period;
            case '-':
                return ViewportKey.Minus;
            case '0':
                return ViewportKey.Zero;
            case '1':
                return ViewportKey.One;
            case '2':
                return ViewportKey.Two;
            case '3':
                return ViewportKey.Three;
            case '4':
                return ViewportKey.Four;
            case '5':
                return ViewportKey.Five;
            case '6':
                return ViewportKey.Six;
            case '7':
                return ViewportKey.Seven;
            case '8':
                return ViewportKey.Eight;
            default:
                return ViewportKey.Nine;
        }
    }
}
