using System.Numerics;

namespace FlickerVoid.EngineLegacy.Rendering.Tests;

/// <summary>A joint of a posed mesh as a test fills it into the palette: turned, then moved, scaled in the bind pose's space.</summary>
internal readonly record struct PosedJoint(Quaternion Rotation, Vector3 Translation, Vector3 Scale)
{
    public static PosedJoint Still { get; } = Moved(Vector3.Zero);

    public static PosedJoint Moved(Vector3 offset) => new(Quaternion.Identity, offset, Vector3.One);
}
