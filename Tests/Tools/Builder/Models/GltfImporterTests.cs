using System.Numerics;

using BCnEncoder.Decoder;
using BCnEncoder.Shared;

using FlickerVoid.Tools.Builder.Models;
using FlickerVoid.Engine.Animation.Clips;
using FlickerVoid.Engine.Animation.Skeletons;
using FlickerVoid.Engine.Graphics.Textures;
using FlickerVoid.Engine.Rendering.Meshes;

using SharpGLTF.Schema2;

namespace FlickerVoid.Tools.Builder.Tests.Models;

public sealed class GltfImporterTests
{
    private readonly GltfImporterTestsBuilder _builder = new();

    [Fact]
    public void ImportsEachVertexWithItsNormalAndUv()
    {
        IReadOnlyList<MeshPart> parts = _builder.WithTriangle().Build();

        MeshVertex[] corners = GltfImporterTestsBuilder.Corners(parts[0]);
        corners.Select(static vertex => vertex.Normal).Should().AllBeEquivalentTo(Vector3.UnitZ);
        corners.Select(static vertex => vertex.Uv).Should().Contain([Vector2.Zero, Vector2.UnitX, Vector2.UnitY]);
    }

    [Fact]
    public void WindsTrianglesClockwise()
    {
        IReadOnlyList<MeshPart> parts = _builder.WithTriangle().Build();

        MeshVertex[] corners = GltfImporterTestsBuilder.Corners(parts[0]);
        Vector3 edge1 = corners[1].Position - corners[0].Position;
        Vector3 edge2 = corners[2].Position - corners[0].Position;
        Vector3 facing = Vector3.Cross(edge1, edge2);
        facing.Z.Should().BeNegative("the counter-clockwise glTF triangle faces +Z, so clockwise order turns its cross product to -Z");
    }

    [Fact]
    public void BakesTheNodeTransformIntoTheVertices()
    {
        Matrix4x4 turnAndMove = Matrix4x4.CreateRotationY(MathF.PI / 2) * Matrix4x4.CreateTranslation(1, 2, 3);
        IReadOnlyList<MeshPart> parts = _builder.WithTriangle().WithNodeTransform(turnAndMove).Build();

        MeshVertex[] corners = GltfImporterTestsBuilder.Corners(parts[0]);
        corners.Select(static vertex => vertex.Position).Should().Contain(new Vector3(1, 2, 3));
        corners[0].Normal.X.Should().BeApproximately(1, 1e-5f);
    }

    [Fact]
    public void KeepsWindingClockwiseUnderAMirroringTransform()
    {
        Matrix4x4 mirror = Matrix4x4.CreateScale(1, 1, -1);
        IReadOnlyList<MeshPart> parts = _builder.WithTriangle().WithNodeTransform(mirror).Build();

        MeshVertex[] corners = GltfImporterTestsBuilder.Corners(parts[0]);
        Vector3 edge1 = corners[1].Position - corners[0].Position;
        Vector3 edge2 = corners[2].Position - corners[0].Position;
        Vector3 facing = Vector3.Cross(edge1, edge2);
        Vector3 normal = corners[0].Normal;
        Vector3.Dot(facing, normal).Should().BeNegative("clockwise triangles face away from their cross product");
    }

    [Fact]
    public void ImportsTheBaseColorFactor()
    {
        Vector4 orange = new(1, 0.5f, 0, 1);
        IReadOnlyList<MeshPart> parts = _builder.WithTriangle().WithBaseColor(orange).Build();

        parts[0].Material.BaseColor.Should().Be(orange);
        parts[0].Material.BaseColorTexture.Should().BeNull();
    }

    [Fact]
    public void CompressesTheBaseColorTextureToSrgbBc7()
    {
        IReadOnlyList<MeshPart> parts = _builder.WithTriangle().WithRedBlueTexture().Build();

        DdsImage? texture = parts[0].Material.BaseColorTexture;
        texture.Should().NotBeNull();
        texture.Width.Should().Be(2);
        texture.Height.Should().Be(1);
        texture.Format.Should().Be(PixelFormat.Bc7UNormSrgb);
        texture.MipLevels.Should().Be(2);
        byte[] topLevel = texture.Data[..16];
        BcDecoder decoder = new();
        ColorRgba32[] texels = decoder.DecodeRaw(topLevel, 2, 1, CompressionFormat.Bc7);
        texels[0].r.Should().BeInRange(250, 255);
        texels[0].b.Should().BeInRange(0, 5);
        texels[1].r.Should().BeInRange(0, 5);
        texels[1].b.Should().BeInRange(250, 255);
    }

    [Fact]
    public void LeavesRigidModelsUnskinnedAndWithoutARig()
    {
        ModelRoot model = _builder.WithTriangle().BuildModel();

        ModelData data = GltfImporter.Import(model);
        Rig? rig = GltfImporter.ImportRig(model);

        data.Parts[0].Skin.Should().BeNull();
        rig.Should().BeNull();
    }

    [Fact]
    public void ImportsTheJointsAndWeightsOfSkinnedVertices()
    {
        ModelData data = _builder.WithTriangle().WithMovingJoint(Vector3.Zero, Vector3.UnitX, 1).BuildData();

        SkinData skin = data.Parts[0].Skin!;
        skin.Influences.Should().Be(4);
        skin.VertexCount.Should().Be(data.Parts[0].Vertices.Length);
        skin.GetJoint(0, 0).Should().Be(1);
        skin.GetWeight(0, 0).Should().Be(1);
        skin.Method.Should().Be(SkinMethod.DualQuaternion);
    }

    [Fact]
    public void ImportsEightJointsAVertexStrongestFirst()
    {
        ModelData data = _builder.WithTriangle().WithEightJoints().BuildData();

        SkinData skin = data.Parts[0].Skin!;
        skin.Influences.Should().Be(8);
        int[] joints = [.. Enumerable.Range(0, 8).Select(slot => skin.GetJoint(0, slot))];
        float[] weights = [.. Enumerable.Range(0, 8).Select(slot => skin.GetWeight(0, slot))];
        joints.Should().Equal(0, 1, 2, 3, 4, 5, 6, 7);
        weights.Should().BeInDescendingOrder();
        weights[0].Should().BeApproximately(8 / 36f, 1 / 255f);
        weights.Sum().Should().BeApproximately(1, 1e-5f);
    }

    [Theory]
    [InlineData("linear", SkinMethod.Linear)]
    [InlineData("dualQuaternion", SkinMethod.DualQuaternion)]
    public void BlendsASkinAsItsMeshAsks(string property, SkinMethod method)
    {
        ModelData data = _builder.WithTriangle().WithMovingJoint(Vector3.Zero, Vector3.UnitX, 1).WithSkinning(property).BuildData();

        data.Parts[0].Skin!.Method.Should().Be(method);
    }

    [Fact]
    public void ASkinningPropertyItDoesNotKnowThrows()
    {
        GltfImporterTestsBuilder builder = _builder.WithTriangle().WithMovingJoint(Vector3.Zero, Vector3.UnitX, 1).WithSkinning("smooth");

        Action import = () => builder.BuildData();

        import.Should().Throw<InvalidDataException>().WithMessage("*smooth*");
    }

    [Fact]
    public void NumbersTheJointsSoEachComesAfterItsParent()
    {
        ModelRoot model = _builder.WithTriangle().WithMovingJoint(Vector3.Zero, Vector3.UnitX, 1).WithJointsChildFirst().BuildModel();

        ModelData data = GltfImporter.Import(model);
        Rig rig = GltfImporter.ImportRig(model)!;

        rig.Names.Should().Equal("Root", "Moving");
        rig.Parents.Should().Equal(-1, 0);
        data.Parts[0].Skin!.GetJoint(0, 0).Should().Be(1, "the vertex follows the moving joint, second in the rig though first in the skin");
    }

    [Fact]
    public void ImportsTheRigWithItsRestPoseInverseBindsAndTakes()
    {
        ModelRoot model = _builder.WithTriangle().WithMovingJoint(Vector3.Zero, new Vector3(2, 0, 0), 1).BuildModel();

        Rig rig = GltfImporter.ImportRig(model)!;

        rig.Rest[1].Translation.Should().Be(Vector3.Zero);
        rig.InverseBinds[1].Translation.Should().Be(Vector3.Zero);
        Clip take = rig.Takes.Should().ContainSingle().Subject;
        take.Name.Should().Be("Move");
        take.Duration.Should().BeApproximately(1, 1e-5f);
    }

    [Fact]
    public void PlacesTheRootJointByTheNodesAboveIt()
    {
        Matrix4x4 armature = Matrix4x4.CreateScale(0.01f) * Matrix4x4.CreateTranslation(0, 0, 5);
        ModelRoot model = _builder.WithTriangle().WithMovingJoint(Vector3.Zero, Vector3.UnitX, 1).WithArmature(armature).BuildModel();

        Rig rig = GltfImporter.ImportRig(model)!;

        rig.Parents.Should().Equal(-1, 0);
        rig.Rest[0].Translation.Should().Be(new Vector3(0, 0, 5));
        rig.Rest[0].Scale.X.Should().BeApproximately(0.01f, 1e-6f);
        rig.Rest[1].Translation.Should().Be(Vector3.Zero, "the moving joint hangs straight from the root");
    }

    [Fact]
    public void SamplesATakeAtTheRateItsKeysWereMadeAt()
    {
        Vector3[] offsets = [.. Enumerable.Range(0, 25).Select(static key => new Vector3(key / 24f, 0, 0))];
        ModelRoot model = _builder.WithTriangle().WithMovingJoint(1 / 24f, offsets).BuildModel();

        RawClip take = GltfImporter.ImportTake(model, "Move");

        take.FrameRate.Should().Be(24);
        take.FrameCount.Should().Be(25);
        take.Joints.Should().Equal("Root", "Moving");
        take.Frames[(12 * 2) + 1].Translation.X.Should().BeApproximately(0.5f, 1e-5f);
    }

    [Fact]
    public void ATakeTheModelLacksThrows()
    {
        ModelRoot model = _builder.WithTriangle().WithMovingJoint(Vector3.Zero, Vector3.UnitX, 1).BuildModel();

        Action import = () => GltfImporter.ImportTake(model, "Jump");

        import.Should().Throw<InvalidDataException>().WithMessage("*Jump*");
    }

    [Fact]
    public void KeepsTheNameOfEachPartsNodeAndOfTheNodesItHangsUnder()
    {
        IReadOnlyList<MeshPart> parts = _builder.WithTriangle().WithNodes("door.1", "Handle.001").Build();

        parts[0].Nodes.Should().Equal("Handle.001", "door.1");
    }

    [Fact]
    public void APartPropertyOnANodeStandsForItsName()
    {
        IReadOnlyList<MeshPart> parts = _builder.WithTriangle().WithNodes("Van", "Cube.004", part: "body").Build();

        parts[0].Nodes.Should().Equal("body", "Van");
    }
}
