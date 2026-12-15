using System.Numerics;

using FlickerVoid.EngineLegacy.Animation.Skeletons;
using FlickerVoid.EngineLegacy.Rendering.Meshes;
using FlickerVoid.Tools.Builder.Models;

namespace FlickerVoid.Tools.Builder.Tests.Models;

public sealed class ModelImporterTests : IDisposable
{
    private readonly ModelImporterTestsBuilder _files = new();

    public void Dispose()
    {
        _files.Dispose();
    }

    [Fact]
    public void ItsVersionCarriesTheModelAndRigFormatsSoAChangeToEitherBuildsModelsAgain()
    {
        int version = new ModelImporter().Version;

        (version % 100).Should().Be(RigFile.Version);
        (version / 100 % 100).Should().Be(ModelFile.Version);
        (version / 10000).Should().Be(ModelImporter.OwnVersion);
    }

    [Fact]
    public void BakesAModelIntoAFileTheGameReads()
    {
        Vector4 orange = new(1, 0.5f, 0, 1);
        _files.WithGlb("Props/Crate.glb", model => model.WithQuad(1).WithBaseColor(orange).WithMovingJoint(Vector3.Zero, Vector3.UnitX, 1));
        AssetBuilder builder = _files.Build();

        BuildReport report = _files.BuildAll(builder);

        report.Failed.Should().BeEmpty();
        ModelData model = _files.ReadOutput("Props/Crate.slmodel");
        MeshPart part = model.Parts.Should().ContainSingle().Subject;
        part.Indices.Should().HaveCount(6);
        part.Skin!.VertexCount.Should().Be(part.Vertices.Length);
        part.Material.BaseColor.Should().Be(orange);
        Rig rig = _files.ReadRig("Props/Crate.slrig");
        rig.Names.Should().Equal("Root", "Moving");
        rig.Takes.Should().ContainSingle().Which.Name.Should().Be("Move");
        rig.Radii.Should().Equal([0, MathF.Sqrt(2)], static (radius, expected) => MathF.Abs(radius - expected) < 1e-5f, "only the moving joint weighs the quad, whose corners lie a diagonal from it");
    }

    [Fact]
    public void ImportsAModelWhoseWeightsDoNotAddUpToOne()
    {
        _files.WithGlb("Worker.glb", static model => model.WithQuad(1).WithMovingJoint(Vector3.Zero, Vector3.UnitX, 1).WithWeightsScaledBy(0.9f));
        AssetBuilder builder = _files.Build();

        BuildReport report = _files.BuildAll(builder);

        report.Failed.Should().BeEmpty("exporters often leave weights a little off one, which the skin scales back");
        ModelData model = _files.ReadOutput("Worker.slmodel");
        model.Parts[0].Skin!.GetWeight(0, 0).Should().Be(1);
    }

    [Fact]
    public void ReachesAsFarAsTheMorphsCanMoveTheSkin()
    {
        _files.WithGlb("Face.glb", static model => model.WithQuad(1).WithMovingJoint(Vector3.Zero, Vector3.UnitX, 1).WithMorphTarget("Smile", new Vector3(1, 1, 0), new Vector3(1, 1, 0)));
        AssetBuilder builder = _files.Build();

        _files.BuildAll(builder);

        Rig rig = _files.ReadRig("Face.slrig");
        rig.Morphs.Should().Equal("Smile");
        rig.Radii[1].Should().BeApproximately(2 * MathF.Sqrt(2), 1e-5f, "the smile moves the corner a diagonal farther from the joint");
        _files.ReadOutput("Face.slmodel").Morphs.Should().Equal("Smile");
    }

    [Fact]
    public void LeavesNoRigBesideARigidModel()
    {
        _files.WithGlb("Props/Crate.glb", static model => model.WithQuad(1));
        AssetBuilder builder = _files.Build();

        _files.BuildAll(builder);

        _files.HasOutput("Props/Crate.slmodel").Should().BeTrue();
        _files.HasOutput("Props/Crate.slrig").Should().BeFalse();
    }

    [Fact]
    public void ImportsAModelAsTheSettingsFileBesideItSays()
    {
        _files.WithGlb("Props/Roof.glb", static model => model.WithRoof());
        _files.WithSettings("Props/Roof.glb", """{ "normals": "Flat" }""");
        AssetBuilder builder = _files.Build();

        _files.BuildAll(builder);

        ModelData model = _files.ReadOutput("Props/Roof.slmodel");
        model.Parts[0].Vertices.Should().HaveCount(6, "flat normals split the ridge the file's normals shared");
    }

    [Fact]
    public void AddsASimplifiedLevelOfEachPartForEachShareTheSettingsKeep()
    {
        _files.WithGlb("Hero.glb", static model => model.WithRoof().WithNodes("Hero", "Body"));
        _files.WithSettings("Hero.glb", """{ "lods": [0.5, 0.25] }""");
        AssetBuilder builder = _files.Build();

        _files.BuildAll(builder);

        ModelData model = _files.ReadOutput("Hero.slmodel");
        model.Parts.Select(static part => part.Nodes[0]).Should().Equal("Body", "Body_LOD1", "Body_LOD2");
        IReadOnlyList<IReadOnlyList<string>> nodes = [.. model.Parts.Select(static part => part.Nodes)];
        MeshLods.Plan(nodes).Count.Should().Be(3);
    }

    [Fact]
    public void NamesAnUnnamedPartSoItsSimplifiedLevelTakesItsPlace()
    {
        _files.WithGlb("Crate.glb", static model => model.WithRoof());
        _files.WithSettings("Crate.glb", """{ "lods": [0.5] }""");
        AssetBuilder builder = _files.Build();

        _files.BuildAll(builder);

        ModelData model = _files.ReadOutput("Crate.slmodel");
        IReadOnlyList<IReadOnlyList<string>> nodes = [.. model.Parts.Select(static part => part.Nodes)];
        MeshLevels levels = MeshLods.Plan(nodes);
        levels.PartsAt(0).ToArray().Should().Equal(0);
        levels.PartsAt(1).ToArray().Should().Equal(1);
    }

    [Fact]
    public void ScalesTheModelSkipsTakesAndNamesTheSkeletonAsTheSettingsSay()
    {
        _files.WithGlb("Worker.glb", static model => model.WithQuad(1).WithMovingJoint(Vector3.Zero, Vector3.UnitX, 1));
        _files.WithSettings("Worker.glb", """{ "scale": 0.5, "skeleton": "Engine/Animation/Humanoid.slskeleton", "skippedTakes": ["Move"] }""");
        AssetBuilder builder = _files.Build();

        _files.BuildAll(builder);

        ModelData model = _files.ReadOutput("Worker.slmodel");
        float widest = model.Parts[0].Vertices.Max(static vertex => MathF.Abs(vertex.Position.X));
        widest.Should().BeApproximately(0.5f, 1e-5f, "the quad is 2 wide in the file and half that in the game");
        Rig rig = _files.ReadRig("Worker.slrig");
        rig.Takes.Should().BeEmpty();
        rig.Skeleton.Should().Be("Engine/Animation/Humanoid.slskeleton");
    }

    [Fact]
    public void RebuildsAModelWhenItsSettingsChange()
    {
        _files.WithGlb("Props/Roof.glb", static model => model.WithRoof());
        AssetBuilder builder = _files.Build();
        _files.BuildAll(builder);
        _files.WithSettings("Props/Roof.glb", """{ "normals": "Flat" }""");

        BuildReport report = _files.BuildAll(builder);

        report.Built.Should().Contain("Props/Roof.glb");
    }

    [Fact]
    public void RebuildsAGltfWhenAnImageItNamesChanges()
    {
        _files.WithGltf("Quad.gltf", static model => model.WithQuad(1).WithRedBlueTexture());
        AssetBuilder builder = _files.Build();
        _files.BuildAll(builder);
        _files.OverwriteImages(GltfImporterTestsBuilder.BlueRedPng);

        BuildReport report = _files.BuildAll(builder);

        report.Built.Should().Contain("Quad.gltf");
    }
}
