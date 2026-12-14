namespace FlickerVoid.EngineLegacy.Animation.Procedural;

/// <summary>A look found on a skeleton: the joints that turn with their shares, the eyes, and the limits in radians.</summary>
public sealed record RigLook(int[] Joints, float[] Shares, int[] Eyes, float Yaw, float Pitch);
