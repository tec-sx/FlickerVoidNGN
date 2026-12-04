using System.Numerics;

using FlickerVoid.Engine.Animation.Clips;
using FlickerVoid.Engine.Animation.Skeletons;

namespace FlickerVoid.Editor.Assets.Tests.Clips;

/// <summary>A raw clip of a chain of three joints, a metre apart, its middle one swinging for two seconds at 30 frames a second.</summary>
internal static class ClipCompressionMeasureTestsBuilder
{
    public static RawClip MakeSwing()
    {
        string[] joints = ["root", "arm", "hand"];
        int[] parents = [-1, 0, 1];
        JointTransform[] rest = [new(Quaternion.Identity, Vector3.Zero, Vector3.One), new(Quaternion.Identity, Vector3.UnitY, Vector3.One), new(Quaternion.Identity, Vector3.UnitY, Vector3.One)];
        const int Frames = 61;
        JointTransform[] frames = new JointTransform[Frames * joints.Length];
        for (int frame = 0; frame < Frames; frame++)
        {
            float angle = MathF.Sin(frame / 30f * 3) * 1.2f;
            frames[frame * 3] = rest[0];
            frames[(frame * 3) + 1] = rest[1] with { Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, angle) };
            frames[(frame * 3) + 2] = rest[2];
        }

        return new RawClip
        {
            Name = "Swing",
            FrameRate = 30,
            FrameCount = Frames,
            Joints = joints,
            Parents = parents,
            Rest = rest,
            Frames = frames,
        };
    }
}
