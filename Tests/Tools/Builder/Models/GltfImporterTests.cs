using System.Numerics;

using BCnEncoder.Decoder;
using BCnEncoder.Shared;

using FlickerVoid.Tools.Builder.Models;
using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Skeletons;
using FlickerVoid.Tools.Builder.Formats;
using Straylight.Engine.Managers.Graphics.Textures;

using SharpGLTF.Schema2;

using SkinMethod = Straylight.Engine.Managers.Graphics.Meshes.SkinMethod;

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
    public void GivesEachTriangleOfAModelWithoutNormalsItsOwnFlatNormal()
    {
        IReadOnlyList<MeshPart> parts = _builder.WithRoof().WithoutNormals().Build();

        MeshPart part = parts[0];
        part.Vertices.Should().HaveCount(6, "the ridge's corners split, one for each side, as glTF asks for flat normals when a model has none");
        Vector3 left = Vector3.Normalize(new Vector3(-1, 0, 1));
        Vector3 right = Vector3.Normalize(new Vector3(1, 0, 1));
        for (int corner = 0; corner < 3; corner++)
        {
            Vector3 leftNormal = part.Vertices[part.Indices[corner]].Normal;
            Vector3 rightNormal = part.Vertices[part.Indices[3 + corner]].Normal;
            Vector3.Distance(leftNormal, left).Should().BeLessThan(1e-5f, "the left slope faces up and left");
            Vector3.Distance(rightNormal, right).Should().BeLessThan(1e-5f, "the right slope faces up and right");
        }
    }

    [Fact]
    public void KeepsTheSkinOfEveryCornerOfAModelWithoutNormals()
    {
        ModelData data = _builder.WithRoof().WithoutNormals().WithMovingJoint(Vector3.Zero, Vector3.UnitX, 1).BuildData();

        MeshPart part = data.Parts[0];
        SkinData skin = part.Skin!;
        skin.VertexCount.Should().Be(part.Vertices.Length);
        int[] joints = [.. Enumerable.Range(0, skin.VertexCount).Select(vertex => skin.GetJoint(vertex, 0))];
        float[] weights = [.. Enumerable.Range(0, skin.VertexCount).Select(vertex => skin.GetWeight(vertex, 0))];
        joints.Should().AllBeEquivalentTo(1, "every corner follows the moving joint wholly, as the vertex it was split from did");
        weights.Should().AllBeEquivalentTo(1f);
    }

    [Fact]
    public void FlattensTheNormalsAModelHasWhenItsSettingsAskForFlat()
    {
        ModelImportSettings flat = new() { Normals = ModelNormals.Flat };

        IReadOnlyList<MeshPart> parts = _builder.WithRoof().WithSettings(flat).Build();

        MeshPart part = parts[0];
        part.Vertices.Should().HaveCount(6);
        Vector3 left = Vector3.Normalize(new Vector3(-1, 0, 1));
        Vector3.Distance(part.Vertices[part.Indices[0]].Normal, left).Should().BeLessThan(1e-5f, "the file's upward normals give way to the slope's own");
    }

    [Fact]
    public void SmoothsNormalsAcrossEdgesGentlerThanTheSmoothingAngle()
    {
        ModelImportSettings smooth = new() { Normals = ModelNormals.Smooth, SmoothingAngle = 100 };

        IReadOnlyList<MeshPart> parts = _builder.WithRoof().WithoutNormals().WithSettings(smooth).Build();

        MeshPart part = parts[0];
        part.Vertices.Should().HaveCount(4, "the slopes meet at 90 degrees, gentler than 100, so they share the ridge's corners");
        Vector3 ridge = part.Vertices.Single(static vertex => vertex.Position == new Vector3(0, 0, 1)).Normal;
        Vector3 eave = part.Vertices.Single(static vertex => vertex.Position == new Vector3(-1, 0, 0)).Normal;
        Vector3.Distance(ridge, Vector3.UnitZ).Should().BeLessThan(1e-5f, "the ridge faces between the slopes");
        Vector3.Distance(eave, Vector3.Normalize(new Vector3(-1, 0, 1))).Should().BeLessThan(1e-5f, "an eave lies on its slope alone");
    }

    [Fact]
    public void KeepsEdgesSharperThanTheSmoothingAngleHard()
    {
        ModelImportSettings smooth = new() { Normals = ModelNormals.Smooth, SmoothingAngle = 60 };

        IReadOnlyList<MeshPart> parts = _builder.WithRoof().WithSettings(smooth).Build();

        MeshPart part = parts[0];
        part.Vertices.Should().HaveCount(6, "the slopes meet at 90 degrees, sharper than 60, so the ridge splits");
        Vector3 left = Vector3.Normalize(new Vector3(-1, 0, 1));
        Vector3 right = Vector3.Normalize(new Vector3(1, 0, 1));
        for (int corner = 0; corner < 3; corner++)
        {
            Vector3.Distance(part.Vertices[part.Indices[corner]].Normal, left).Should().BeLessThan(1e-5f);
            Vector3.Distance(part.Vertices[part.Indices[3 + corner]].Normal, right).Should().BeLessThan(1e-5f);
        }
    }

    [Fact]
    public void KeepsTheSkinOfEveryVertexItSmooths()
    {
        ModelImportSettings smooth = new() { Normals = ModelNormals.Smooth, SmoothingAngle = 60 };

        ModelData data = _builder.WithRoof().WithSettings(smooth).WithMovingJoint(Vector3.Zero, Vector3.UnitX, 1).BuildData();

        MeshPart part = data.Parts[0];
        SkinData skin = part.Skin!;
        skin.VertexCount.Should().Be(part.Vertices.Length);
        int[] joints = [.. Enumerable.Range(0, skin.VertexCount).Select(vertex => skin.GetJoint(vertex, 0))];
        joints.Should().AllBeEquivalentTo(1);
    }

    [Theory]
    [InlineData("mixamorig:")]
    [InlineData("mixamorig1:")]
    public void TakesTheNamespaceOffJointNames(string prefix)
    {
        ModelRoot model = _builder.WithTriangle().WithMovingJoint(Vector3.Zero, Vector3.UnitX, 1).WithJointNamespace(prefix).BuildModel();

        Rig rig = GltfImporter.ImportRig(model)!;

        rig.Names.Should().Equal(["Root", "Moving"], "Mixamo writes its joints as mixamorig:Hips, numbered when one account rigs several, and skeletons name them bare");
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
    public void ImportsASkinnedMeshsMorphTargetsAsTheMovesOfTheVerticesTheyMove()
    {
        Vector3 topRight = new(1, 1, 0);
        Vector3 bottomLeft = new(-1, -1, 0);
        ModelData data = _builder.WithQuad(1).WithMovingJoint(Vector3.Zero, Vector3.UnitX, 1).WithMorphTarget("Smile", topRight, new Vector3(0, 0.5f, 0)).WithMorphTarget("Blink", bottomLeft, new Vector3(0.25f, 0, 0)).BuildData();

        data.Morphs.Should().Equal("Smile", "Blink");
        MeshPart part = data.Parts.Should().ContainSingle().Subject;
        GltfImporterTestsBuilder.MorphsAt(part, topRight).Should().ContainSingle().Which.Should().Equal(new MorphDelta(0, new Vector3(0, 0.5f, 0), Vector3.Zero));
        GltfImporterTestsBuilder.MorphsAt(part, bottomLeft).Should().ContainSingle().Which.Should().Equal(new MorphDelta(1, new Vector3(0.25f, 0, 0), Vector3.Zero));
        part.Morphs!.Deltas.Should().HaveCount(2, "the corners no target moves have no entries");
        part.Morphs.Starts.Should().HaveCount(part.Vertices.Length + 1);
    }

    [Fact]
    public void NamesAMeshsUnnamedMorphTargetsAfterTheMeshAndTheirPlace()
    {
        ModelData data = _builder.WithQuad(1).WithMovingJoint(Vector3.Zero, Vector3.UnitX, 1).WithMorphTarget(null, new Vector3(1, 1, 0), Vector3.UnitX).WithMorphTarget(null, new Vector3(-1, -1, 0), Vector3.UnitY).BuildData();

        data.Morphs.Should().Equal("Mesh.0", "Mesh.1");
    }

    [Fact]
    public void KeepsTheMorphsOfTheCornerEachNewVertexWasMadeFrom()
    {
        Vector3 topRight = new(1, 1, 0);
        ModelData data = _builder.WithQuad(1).WithoutNormals().WithMovingJoint(Vector3.Zero, Vector3.UnitX, 1).WithMorphTarget("Smile", topRight, new Vector3(0, 0.5f, 0)).BuildData();

        MeshPart part = data.Parts[0];
        part.Vertices.Should().HaveCount(6, "each triangle's flat normal gives it corners of its own");
        GltfImporterTestsBuilder.MorphsAt(part, topRight).Should().HaveCount(2).And.AllSatisfy(static run => run.Should().Equal(new MorphDelta(0, new Vector3(0, 0.5f, 0), Vector3.Zero)));
    }

    [Fact]
    public void ImportsTheMorphsOfAModelsRigAndItsMorphAnimationsAsCurvesNamedAfterThem()
    {
        ModelRoot model = _builder.WithQuad(1).WithMovingJoint(Vector3.Zero, Vector3.UnitX, 1)
            .WithMorphTarget("Smile", new Vector3(1, 1, 0), Vector3.UnitY).WithMorphTarget("Blink", new Vector3(-1, -1, 0), Vector3.UnitX)
            .WithMorphKey(0, 0, 0).WithMorphKey(1, 1, 0.5f).BuildModel();

        Rig rig = GltfImporter.ImportRig(model)!;
        RawClip take = GltfImporter.ImportTake(model, "Move");

        rig.Morphs.Should().Equal("Smile", "Blink");
        take.Curves["Smile"].Should().Equal([0, 1], static (value, expected) => MathF.Abs(value - expected) < 1e-5f);
        take.Curves["Blink"].Should().Equal([0, 0.5f], static (value, expected) => MathF.Abs(value - expected) < 1e-5f);
        rig.Takes[0].Curves.Select(static curve => curve.Name).Should().BeEquivalentTo("Smile", "Blink");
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
    public void ScalesTheMeshTheRigAndTheTakesAsTheSettingsSay()
    {
        ModelImportSettings half = new() { Scale = 0.5f };
        Matrix4x4 armature = Matrix4x4.CreateTranslation(0, 0, 4);
        ModelRoot model = _builder.WithQuad(1).WithMovingJoint(Vector3.Zero, new Vector3(2, 0, 0), 1).WithArmature(armature).WithMorphTarget("Smile", new Vector3(1, 1, 0), new Vector3(0, 1, 0)).BuildModel();
        ModelData plain = GltfImporter.Import(model);

        ModelData data = GltfImporter.Import(model, half);
        Rig rig = GltfImporter.ImportRig(model, settings: half)!;
        RawClip take = GltfImporter.ImportTake(model, "Move", half.Scale);

        Vector3 corner = plain.Parts[0].Vertices[0].Position;
        data.Parts[0].Vertices[0].Position.Should().Be(corner * 0.5f);
        data.Parts[0].Morphs!.Deltas.Should().ContainSingle().Which.Position.Should().Be(new Vector3(0, 0.5f, 0));
        rig.Rest[0].Translation.Should().Be(new Vector3(0, 0, 2));
        rig.InverseBinds[0].Translation.Should().Be(new Vector3(0, 0, -2));
        int last = (take.FrameCount - 1) * take.Joints.Length;
        take.Frames[last + 1].Translation.X.Should().BeApproximately(1, 1e-5f, "the joint slides 2 in the file and half that in the game");
        take.Rest[0].Translation.Should().Be(new Vector3(0, 0, 2));
    }

    [Fact]
    public void LeavesOutOfTheRigTheTakesTheSettingsSkipAndNamesTheirSkeleton()
    {
        ModelImportSettings settings = new() { SkippedTakes = ["Move"], Skeleton = "Extensions/Biped/Humanoid.slskeleton" };
        ModelRoot model = _builder.WithTriangle().WithMovingJoint(Vector3.Zero, Vector3.UnitX, 1).BuildModel();

        Rig rig = GltfImporter.ImportRig(model, settings: settings)!;

        rig.Takes.Should().BeEmpty();
        rig.Skeleton.Should().Be("Extensions/Biped/Humanoid.slskeleton");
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
