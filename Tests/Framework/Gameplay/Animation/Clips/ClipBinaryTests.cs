using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.Tests.Clips;

public sealed class ClipBinaryTests
{
    private readonly ClipCompressorTestsBuilder _builder = new ClipCompressorTestsBuilder();

    [Fact]
    public void ADamagedClipIsRefusedOrStillPosesABody()
    {
        Clip clip = _builder.WithFrames(20).WithSwing("arm_l", Vector3.UnitY, 0.5f, 1).WithBob("pelvis", 0.1f).WithCurve("Blink", static time => time).Build();
        Body body = _builder.CreateBody("Blink");
        using MemoryStream stream = new MemoryStream();
        ClipBinary.Write(clip, stream);

        int refused = DamagedFiles.Read(stream.ToArray(), ClipBinary.Read, read => Pose(read, body));

        refused.Should().BeGreaterThan(clip.Data.Length);
    }

    private static void Pose(Clip clip, Body body)
    {
        ClipBinding binding = new ClipBinding(clip, body);
        for (int step = -1; step < 4; step++)
        {
            JointTransform[] joints = ClipCompressorTestsBuilder.SampleModel(binding, step * 0.21f);
            joints.All(static joint => float.IsFinite(joint.Translation.LengthSquared()) && float.IsFinite(joint.Rotation.LengthSquared())).Should().BeTrue("a clip that was read poses its body");
        }
    }
}
