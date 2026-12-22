using System;
using System.IO;
using System.Numerics;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.Tests.Skeletons;

public sealed class RigFileTests
{
    [Fact]
    public void ReadsWhatItWrites()
    {
        Quaternion turned = Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.5f);
        JointTransform bone = new JointTransform(turned, new Vector3(0, 1, 0), new Vector3(0.01f));
        Rig rig = new RigTestsBuilder().WithJoint("root", null, Vector3.Zero).WithJoint("bone", "root", bone).WithTake("Slide", "bone", Vector3.UnitX).WithTake("Still", "bone", Vector3.Zero, loop: false).WithRadius("bone", 0.4f).WithMorph("Blink").WithMorph("Smile").Build().WithSkeleton("Skeletons/Humanoid.slskeleton");
        using MemoryStream stream = new MemoryStream();

        RigFile.Write(rig, stream);
        stream.Position = 0;
        Rig read = RigFile.Read(stream);

        read.Names.Should().Equal("root", "bone");
        read.Parents.Should().Equal(-1, 0);
        read.Rest.Should().Equal(rig.Rest);
        read.InverseBinds.Should().Equal(rig.InverseBinds);
        read.Radii.Should().Equal(0, 0.4f);
        read.Morphs.Should().Equal("Blink", "Smile");
        read.Skeleton.Should().Be("Skeletons/Humanoid.slskeleton");
        read.Takes.Select(static take => take.Name).Should().Equal("Slide", "Still");
        read.Takes[1].Loop.Should().BeFalse();
        read.Takes[0].Data.Should().Equal(rig.Takes[0].Data);
        stream.Position.Should().Be(stream.Length);
    }

    [Fact]
    public void FindsATakeByNameAndTheFirstForNone()
    {
        Rig rig = new RigTestsBuilder().WithJoint("root", null, Vector3.Zero).WithTake("Walk", "root", Vector3.UnitX).WithTake("Run", "root", Vector3.UnitX).Build();

        rig.FindTake("Run")!.Name.Should().Be("Run");
        rig.FindTake(null)!.Name.Should().Be("Walk");
        rig.FindTake("Jump").Should().BeNull();
    }

    [Fact]
    public void LiesBesideItsModel()
    {
        Rig.GetPath("Characters/Fox.glb").Should().Be("Characters/Fox.slrig");
    }

    [Fact]
    public void AFileThatIsNotARigThrows()
    {
        using MemoryStream stream = new MemoryStream([1, 2, 3, 4, 5, 6, 7, 8]);

        Action read = () => RigFile.Read(stream);

        read.Should().Throw<InvalidDataException>();
    }

    [Fact]
    public void ADamagedRigIsRefusedOrStillMakesASkeleton()
    {
        Rig rig = new RigTestsBuilder().WithJoint("root", null, Vector3.Zero).WithJoint("bone", "root", Vector3.UnitY).WithTake("Slide", "bone", Vector3.UnitX).WithRadius("bone", 0.4f).WithMorph("Blink").Build();
        using MemoryStream stream = new MemoryStream();
        RigFile.Write(rig, stream);

        int refused = DamagedFiles.Read(stream.ToArray(), RigFile.Read, static read =>
        {
            Skeleton skeleton = Skeleton.FromRig(read.Names, read.Parents, read.Rest);
            skeleton.JointCount.Should().Be(read.JointCount);
        });

        refused.Should().BeGreaterThan(rig.JointCount);
    }
}
