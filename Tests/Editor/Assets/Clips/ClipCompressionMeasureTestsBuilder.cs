using System.Numerics;

using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Editor.Assets.Tests.Clips;

/// <summary>
/// A raw clip of a chain of three joints, a metre apart, its middle one swinging for two seconds at 30 frames a second, its root
/// walking forward at <c>walk</c> metres a second.
/// </summary>
internal static class ClipCompressionMeasureTestsBuilder
{
    public static RawClip MakeSwing(float walk = 0)
    {
        string[] joints = ["root", "arm", "hand"];
        int[] parents = [-1, 0, 1];
        JointTransform[] rest = [new(Quaternion.Identity, Vector3.Zero, Vector3.One), new(Quaternion.Identity, Vector3.UnitY, Vector3.One), new(Quaternion.Identity, Vector3.UnitY, Vector3.One)];
        const int Frames = 61;
        JointTransform[] frames = new JointTransform[Frames * joints.Length];
        for (int frame = 0; frame < Frames; frame++)
        {
            float angle = MathF.Sin(frame / 30f * 3) * 1.2f;
            Vector3 walked = new(0, 0, walk * frame / 30f);
            frames[frame * 3] = new JointTransform(rest[0].Rotation, walked, rest[0].Scale);
            frames[(frame * 3) + 1] = new JointTransform(Quaternion.CreateFromAxisAngle(Vector3.UnitZ, angle), rest[1].Translation, rest[1].Scale);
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
