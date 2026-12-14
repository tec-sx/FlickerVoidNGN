using System.Numerics;

using FlickerVoid.EngineLegacy.Rendering.Cameras;
using FlickerVoid.EngineLegacy.Rendering.Extraction;
using FlickerVoid.EngineLegacy.Rendering.GlobalIllumination;
using FlickerVoid.EngineLegacy.Rendering.Instancing;
using FlickerVoid.EngineLegacy.Rendering.Lighting;
using FlickerVoid.EngineLegacy.Rendering.Meshes;
using FlickerVoid.EngineLegacy.Rendering.Moods;
using FlickerVoid.EngineLegacy.Rendering.Outlines;
using FlickerVoid.EngineLegacy.Rendering.Sky;
using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Greyboxes;
using FlickerVoid.EngineLegacy.Runtime.Solids;

namespace FlickerVoid.EngineLegacy.Rendering.Tests.Extraction;

public sealed class WorldExtractorTests : IDisposable
{
    private readonly WorldExtractorTestsBuilder _builder = new();

    [Fact]
    public void CopiesCamerasWithTheirTransforms()
    {
        Camera camera = new() { OrthographicHeight = 7 };
        Vector3 position = new(1, 2, 3);

        RenderScene scene = _builder.WithCamera(camera, position).Extract();

        scene.Cameras.Should().ContainSingle();
        scene.Cameras[0].Camera.OrthographicHeight.Should().Be(7);
        scene.Cameras[0].Transform.Position.Should().Be(position);
    }

    [Fact]
    public void CopiesTheScenesSkyMaskWithItsNorth()
    {
        SceneEnvironment environment = new() { SkyMask = "Skies/Street.png", North = 30 };

        RenderScene scene = _builder.WithEnvironment(environment).Extract();

        scene.Sky.Should().Be(new RenderSky("Skies/Street.png", 30));
    }

    [Fact]
    public void HasNoSkyMaskWhenTheSceneNamesNone()
    {
        RenderScene scene = _builder.WithEnvironment(new SceneEnvironment()).Extract();

        scene.Sky.Should().BeNull();
    }

    [Fact]
    public void CopiesFogVolumesWithWhereTheyStand()
    {
        FogVolume volume = new() { Shape = FogShape.Ball, Density = 0.5f };
        Transform transform = new() { Position = new Vector3(1, 0, 2), Rotation = Quaternion.CreateFromYawPitchRoll(0.5f, 0, 0) };

        RenderScene scene = _builder.WithFogVolume(volume, transform).Extract();

        scene.FogVolumes.Should().ContainSingle();
        scene.FogVolumes[0].Position.Should().Be(new Vector3(1, 0, 2));
        scene.FogVolumes[0].Rotation.Should().Be(transform.Rotation);
        scene.FogVolumes[0].Volume.Shape.Should().Be(FogShape.Ball);
        scene.FogVolumes[0].Volume.Density.Should().Be(0.5f);
    }

    [Fact]
    public void CopiesInstanceBatchesByTheirEntity()
    {
        InstanceBatch batch = new("Grass.glb");

        RenderScene scene = _builder.WithBatch(batch, out int id).Extract();

        scene.InstanceBatches.Should().Equal(new RenderInstanceBatch(id, batch));
    }

    [Fact]
    public void LeavesOutHiddenInstanceBatches()
    {
        InstanceBatch batch = new("Grass.glb");

        RenderScene scene = _builder.WithHiddenBatch(batch).Extract();

        scene.InstanceBatches.Should().BeEmpty();
    }

    [Fact]
    public void DrawsAShapedGreyboxAsItsShape()
    {
        SolidMesh shape = SolidMesh.Box(new Vector3(1, 2, 1));
        Greybox greybox = new() { Size = new Vector3(4, 3, 0.2f), Mesh = shape, Material = "Glass.fvmat" };

        RenderScene scene = _builder.WithGreybox(greybox, new Transform()).Extract();

        scene.Meshes.Should().ContainSingle();
        scene.Meshes[0].Mesh.Should().Be(GreyboxMesh.GetName(shape));
        scene.Meshes[0].Materials.Should().Equal("Glass.fvmat");
    }

    [Fact]
    public void DrawsAGreyboxAsABoxOfItsSize()
    {
        Greybox greybox = new() { Size = new Vector3(4, 3, 0.2f) };
        Transform transform = new() { Position = new Vector3(1, 0, 2) };

        RenderScene scene = _builder.WithGreybox(greybox, transform).Extract();

        scene.Meshes.Should().ContainSingle();
        scene.Meshes[0].Mesh.Should().Be(GreyboxMesh.GetName(new Vector3(4, 3, 0.2f)));
        scene.Meshes[0].World.Translation.Should().Be(new Vector3(1, 0, 2));
    }

    [Fact]
    public void DrawsAGreyboxsBoxInItsMaterialButNotItsSwaps()
    {
        Greybox box = new() { Material = "Glass/Window.fvmat" };
        Greybox swapped = new() { Material = "Glass/Window.fvmat", Swaps = ["Walls/Plain.glb"], Swap = 1 };

        RenderScene scene = _builder.WithGreybox(box, new Transform()).WithGreybox(swapped, new Transform()).Extract();

        scene.Meshes.Should().HaveCount(2);
        scene.Meshes.Should().ContainSingle(mesh => mesh.Materials != null && mesh.Materials.SequenceEqual(new[] { "Glass/Window.fvmat" }));
        scene.Meshes.Should().ContainSingle(mesh => mesh.Mesh == "Walls/Plain.glb" && mesh.Materials == null);
    }

    [Fact]
    public void DrawsTheSwapModelShownInAGreyboxsPlace()
    {
        Greybox greybox = new() { Swaps = ["Walls/Plain.glb", "Walls/Broken.glb"], Swap = 2 };

        RenderScene scene = _builder.WithGreybox(greybox, new Transform()).Extract();

        scene.Meshes.Should().ContainSingle();
        scene.Meshes[0].Mesh.Should().Be("Walls/Broken.glb");
    }

    [Fact]
    public void CopiesTheLevelAndSkinningAMeshPreviewForces()
    {
        RenderMesh plain = _builder.WithMesh("Fox.glb", new Transform()).Extract().Meshes.Single();
        RenderMesh previewed = _builder.MarkAll(new MeshPreview(2, SkinMethod.Linear)).Extract().Meshes.Single();

        plain.Level.Should().Be(-1);
        plain.Method.Should().BeNull();
        previewed.Level.Should().Be(2);
        previewed.Method.Should().Be(SkinMethod.Linear);
    }

    [Fact]
    public void FlagsTheMeshesAndGreyboxesOfGreyedEntities()
    {
        Greybox greybox = new();

        RenderScene scene = _builder.WithMesh("Van.glb", new Transform()).WithGreybox(greybox, new Transform()).MarkAll(new Greyed()).Extract();

        scene.Meshes.Should().HaveCount(2).And.OnlyContain(mesh => mesh.Flags.HasFlag(MeshFlags.Greyed));
    }

    [Fact]
    public void DrawsNeitherTheOutlinesNorTheDoorwaysOfGreyedEntities()
    {
        Outline outline = new() { Color = new Vector3(1, 0, 0) };
        Doorway doorway = new();

        RenderScene scene = _builder.WithMesh("Door.glb", new Transform(), outline).WithDoorway(doorway, new Transform()).MarkAll(new Greyed()).Extract();

        scene.Meshes.Should().ContainSingle("a greyed level shows no markers");
        scene.Meshes[0].Outline.Should().BeNull();
    }

    [Fact]
    public void LeavesOutTheMeshesAndLightsOfUndrawnEntities()
    {
        Greybox greybox = new();
        PointLight point = new();
        SpotLight spot = new();

        RenderScene scene = _builder.WithMesh("Van.glb", new Transform()).WithGreybox(greybox, new Transform()).WithPointLight(point, Vector3.Zero).WithSpotLight(spot, new Transform()).MarkAll(new Undrawn()).Extract();

        scene.Meshes.Should().BeEmpty();
        scene.PointLights.Should().BeEmpty();
        scene.SpotLights.Should().BeEmpty();
    }

    [Fact]
    public void PutsTheActiveCameraFirstAtItsPosedView()
    {
        Camera still = new() { OrthographicHeight = 7 };
        Camera directed = new() { OrthographicHeight = 3 };
        Camera posedLens = new() { OrthographicHeight = 5 };
        Transform pose = new() { Position = new Vector3(4, 5, 6) };
        ActiveCamera active = new() { Lens = posedLens, Pose = pose };

        RenderScene scene = _builder.WithCamera(still, Vector3.Zero).WithActiveCamera(directed, Vector3.One, active).Extract();

        scene.Cameras.Should().HaveCount(2);
        scene.Cameras[0].Camera.OrthographicHeight.Should().Be(5);
        scene.Cameras[0].Transform.Position.Should().Be(new Vector3(4, 5, 6));
        scene.Cameras[1].Camera.OrthographicHeight.Should().Be(7);
    }

    [Fact]
    public void CopiesTheTransitionTheActiveCameraLaysOver()
    {
        Camera lens = new() { OrthographicHeight = 3 };
        Transform from = new() { Position = new Vector3(1, 2, 3) };
        ActiveCamera active = new() { Lens = lens, Fade = 0.25f, FadeColor = Vector3.UnitX, Dissolve = 0.5f, DissolveLens = lens, DissolvePose = from };

        RenderScene scene = _builder.WithActiveCamera(lens, Vector3.Zero, active).Extract();

        scene.Transition.Fade.Should().Be(0.25f);
        scene.Transition.FadeColor.Should().Be(Vector3.UnitX);
        scene.Transition.Dissolve.Should().Be(0.5f);
        scene.Transition.DissolveFrom.Transform.Position.Should().Be(new Vector3(1, 2, 3));
        scene.Transition.IsVisible.Should().BeTrue();
    }

    [Fact]
    public void CopiesTheActiveCamerasFocus()
    {
        Camera lens = new() { OrthographicHeight = 3 };
        ActiveCamera active = new() { Lens = lens, Focus = new Vector3(1, 2, 3) };

        RenderScene scene = _builder.WithActiveCamera(lens, Vector3.Zero, active).Extract();

        scene.Focus.Should().Be(new Vector3(1, 2, 3));
    }

    [Fact]
    public void LaysNothingOverWithoutADirector()
    {
        RenderScene scene = _builder.WithCamera(new Camera(), Vector3.Zero).Extract();

        scene.Transition.IsVisible.Should().BeFalse();
    }

    [Fact]
    public void FindsTheActiveCameraElseTheFirst()
    {
        Camera still = new() { OrthographicHeight = 7 };
        RenderCamera? first = _builder.WithCamera(still, Vector3.Zero).FindCamera();
        Transform pose = new() { Position = new Vector3(4, 5, 6) };
        ActiveCamera active = new() { Lens = still, Pose = pose };

        RenderCamera? directed = _builder.WithActiveCamera(still, Vector3.One, active).FindCamera();

        first!.Value.Transform.Position.Should().Be(Vector3.Zero);
        directed!.Value.Transform.Position.Should().Be(new Vector3(4, 5, 6));
    }

    [Fact]
    public void CopiesStaticMeshesWithTheirWorldMatrix()
    {
        Transform transform = new() { Position = new Vector3(1, 0, 0), Scale = new Vector3(2) };

        RenderScene scene = _builder.WithMesh("Cube.glb", transform).Extract();

        Matrix4x4 expected = Matrix4x4.CreateScale(2) * Matrix4x4.CreateTranslation(1, 0, 0);
        scene.Meshes.Should().ContainSingle();
        scene.Meshes[0].Mesh.Should().Be("Cube.glb");
        scene.Meshes[0].World.Should().Be(expected);
    }

    [Fact]
    public void CopiesTheOutlineOfOutlinedMeshes()
    {
        Outline outline = new() { Color = new Vector3(0, 1, 0) };

        RenderScene scene = _builder.WithMesh("Cube.glb", new Transform(), outline).WithMesh("Plain.glb", new Transform()).Extract();

        scene.Meshes.Should().HaveCount(2);
        RenderMesh outlined = scene.Meshes.Single(mesh => mesh.Mesh == "Cube.glb");
        RenderMesh plain = scene.Meshes.Single(mesh => mesh.Mesh == "Plain.glb");
        outlined.Outline!.Value.Color.Should().Be(new Vector3(0, 1, 0));
        plain.Outline.Should().BeNull();
    }

    [Fact]
    public void LeavesOutMeshesWithoutAFile()
    {
        RenderScene scene = _builder.WithMesh("", new Transform()).WithMesh("", out _).Extract();

        scene.Meshes.Should().BeEmpty();
    }

    [Fact]
    public void CopiesMeshesWithTheirEntitysId()
    {
        RenderScene scene = _builder.WithMesh("Character.glb", out int id).Extract();

        scene.Meshes.Should().ContainSingle();
        scene.Meshes[0].Id.Should().Be(id, "a skinned mesh's pose is found in the frame's palette by it");
    }

    [Fact]
    public void CopiesPointAndSpotLights()
    {
        PointLight point = new() { Range = 3 };
        Quaternion rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, 1);
        SpotLight spot = new() { Cookie = "Window.png" };
        Transform spotTransform = new() { Position = Vector3.UnitY, Rotation = rotation };

        RenderScene scene = _builder.WithPointLight(point, Vector3.UnitX).WithSpotLight(spot, spotTransform).Extract();

        scene.PointLights.Should().ContainSingle();
        scene.PointLights[0].Light.Range.Should().Be(3);
        scene.PointLights[0].Position.Should().Be(Vector3.UnitX);
        scene.SpotLights.Should().ContainSingle();
        scene.SpotLights[0].Light.Cookie.Should().Be("Window.png");
        scene.SpotLights[0].Rotation.Should().Be(rotation);
    }

    [Fact]
    public void CopiesIrradianceVolumesWithTheirCenter()
    {
        IrradianceVolume volume = new() { Probes = "Room.fvprobes" };

        RenderScene scene = _builder.WithVolume(volume, new Vector3(0, 2, 0)).Extract();

        scene.ProbeVolumes.Should().ContainSingle();
        scene.ProbeVolumes[0].Volume.Probes.Should().Be("Room.fvprobes");
        scene.ProbeVolumes[0].Center.Should().Be(new Vector3(0, 2, 0));
    }

    [Fact]
    public void ReplacesTheLastFramesContent()
    {
        _builder.WithMesh("Cube.glb", new Transform()).Extract();

        RenderScene scene = _builder.Extract();

        scene.Meshes.Should().ContainSingle();
    }

    public void Dispose()
    {
        _builder.Dispose();
    }
}
