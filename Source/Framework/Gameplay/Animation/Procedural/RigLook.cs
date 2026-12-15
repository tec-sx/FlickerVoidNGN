namespace Straylight.Framework.Gameplay.Animation.Procedural;

/// <summary>A look found on a skeleton: the joints that turn with their shares, the eyes, and the limits in radians.</summary>
public sealed class RigLook
{
    public readonly int[] Joints;

    public readonly float[] Shares;

    public readonly int[] Eyes;

    public readonly float Yaw;

    public readonly float Pitch;

    public RigLook(int[] joints, float[] shares, int[] eyes, float yaw, float pitch)
    {
        Joints = joints;
        Shares = shares;
        Eyes = eyes;
        Yaw = yaw;
        Pitch = pitch;
    }
}
