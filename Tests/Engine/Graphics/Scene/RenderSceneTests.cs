using System.Numerics;
using Straylight.Engine.Graphics.Cameras;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Common;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Graphics.Tests.Scene;

public sealed class RenderSceneTests
{
    private static readonly MeshHandle Crate = new MeshHandle(new Handle(3, 1));
    private static readonly MaterialHandle Wood = new MaterialHandle(new Handle(5, 1));
    private static readonly MaterialHandle Brass = new MaterialHandle(new Handle(6, 2));

    [Fact]
    public void KeepsAMeshesRowAcrossTheArrays()
    {
        RenderScene scene = new RenderScene();
        Matrix4x4 world = Matrix4x4.CreateTranslation(1, 2, 3);
        BoundingSphere bounds = new BoundingSphere(new Vector3(1, 2.5f, 3), 0.75f);

        int row = scene.Meshes.Add(42, world, Crate, bounds);
        scene.Meshes.SetMaterials(row, new MaterialHandle[] { Wood, Brass });
        scene.Meshes.Flags[row] = MeshFlags.Uncut;

        MeshInstances meshes = scene.Meshes;
        meshes.Count.Should().Be(1);
        meshes.Id[row].Should().Be(42);
        meshes.BoundsX[row].Should().Be(1);
        meshes.BoundsY[row].Should().Be(2.5f);
        meshes.BoundsZ[row].Should().Be(3);
        meshes.BoundsRadius[row].Should().Be(0.75f);
        meshes.World[row].Should().Be(world);
        meshes.Mesh[row].Should().Be(Crate);
        meshes.Level[row].Should().Be(-1);
        meshes.Outline[row].W.Should().Be(0);
        meshes.Pose[row].Should().Be(-1, "a row draws in its bind pose until it names a pose");
        meshes.Method[row].Should().Be((sbyte)-1);
        meshes.Carrier[row].Should().Be(0, "a row stands in the world until something takes it along");
        meshes.GetMaterial(row, 0).Should().Be(Wood);
        meshes.GetMaterial(row, 1).Should().Be(Brass);
        meshes.GetMaterial(row, 2).IsNone.Should().BeTrue("a part beyond the row's materials draws with the default");
        meshes.Flags[row].Should().Be(MeshFlags.Uncut);
    }

    [Fact]
    public void PutsEachRowsMaterialsAfterTheLast()
    {
        MeshInstances meshes = new MeshInstances();
        BoundingSphere bounds = new BoundingSphere(Vector3.Zero, 1);

        int first = meshes.Add(1, Matrix4x4.Identity, Crate, bounds);
        meshes.SetMaterials(first, new MaterialHandle[] { Wood });
        int second = meshes.Add(2, Matrix4x4.Identity, Crate, bounds);
        meshes.SetMaterials(second, new MaterialHandle[] { Brass, Wood });

        meshes.MaterialStart[second].Should().Be(1);
        meshes.MaterialCount[second].Should().Be(2);
        meshes.MaterialTotal.Should().Be(3);
        meshes.GetMaterial(first, 0).Should().Be(Wood);
        meshes.GetMaterial(second, 0).Should().Be(Brass);
    }

    [Fact]
    public void AddsWithoutAllocatingOnceItHasRoom()
    {
        RenderScene scene = new RenderScene();
        scene.Meshes.EnsureCapacity(1000, 2000);
        scene.PointLights.EnsureCapacity(100);
        BoundingSphere bounds = new BoundingSphere(Vector3.Zero, 1);
        MaterialHandle[] materials = new MaterialHandle[] { Wood, Brass };
        PointLight lamp = PointLight.Default();
        Fill(scene, bounds, materials, lamp);

        long allocated = Allocations.Least(() =>
        {
            scene.Clear();
            Fill(scene, bounds, materials, lamp);
        });

        allocated.Should().Be(0);
        scene.Meshes.Count.Should().Be(1000);
        scene.Meshes.Capacity.Should().Be(1000);
        scene.PointLights.Count.Should().Be(100);
    }

    [Fact]
    public void GrowsWhenItRunsOutOfRoom()
    {
        MeshInstances meshes = new MeshInstances();
        BoundingSphere bounds = new BoundingSphere(Vector3.Zero, 1);

        for (int index = 0; index < 40; index++)
        {
            meshes.Add(index, Matrix4x4.Identity, Crate, bounds);
        }

        meshes.Count.Should().Be(40);
        meshes.Capacity.Should().BeGreaterThanOrEqualTo(40);
        meshes.Id[39].Should().Be(39);
        meshes.World.Length.Should().Be(meshes.Capacity);
    }

    [Fact]
    public void CopiesAnotherScene()
    {
        RenderScene other = new RenderScene();
        BoundingSphere bounds = new BoundingSphere(Vector3.Zero, 1);
        int row = other.Meshes.Add(7, Matrix4x4.Identity, Crate, bounds);
        other.Meshes.SetMaterials(row, new MaterialHandle[] { Brass });
        other.Meshes.Carrier[row] = 12;
        SpotLight spot = SpotLight.Default();
        spot.OuterConeAngle = 45;
        other.SpotLights.Add(new Vector3(0, 3, 0), Quaternion.Identity, spot);
        CameraProjection lens = CameraProjection.Orthographic(10, 0.1f, 100);
        CameraSetup camera = CameraSetup.FromPose(lens, new Vector3(0, 5, 10), Quaternion.Identity);
        other.AddCamera(camera);
        other.Cuts = 3;
        other.GroundColorRect = new Vector4(1, 2, 3, 4);
        RenderScene scene = new RenderScene();

        scene.CopyFrom(other);

        scene.Meshes.Count.Should().Be(1);
        scene.Meshes.Id[0].Should().Be(7);
        scene.Meshes.GetMaterial(0, 0).Should().Be(Brass);
        scene.Meshes.Carrier[0].Should().Be(12);
        scene.SpotLights.Count.Should().Be(1);
        scene.SpotLights.OuterConeAngle[0].Should().Be(45);
        scene.SpotLights.Y[0].Should().Be(3);
        scene.CameraCount.Should().Be(1);
        scene.Cameras[0].Position.Should().Be(new Vector3(0, 5, 10));
        scene.Cuts.Should().Be(3);
        scene.GroundColorRect.Should().Be(new Vector4(1, 2, 3, 4));
    }

    [Fact]
    public void ClearsEveryCountButKeepsTheRoom()
    {
        RenderScene scene = new RenderScene();
        BoundingSphere bounds = new BoundingSphere(Vector3.Zero, 1);
        scene.Meshes.Add(1, Matrix4x4.Identity, Crate, bounds);
        scene.PointLights.Add(Vector3.Zero, PointLight.Default());
        scene.AddCamera(new CameraSetup(CameraProjection.Perspective(60, 0.1f, 100), Matrix4x4.Identity, Vector3.Zero));
        int capacity = scene.Meshes.Capacity;

        scene.Clear();

        scene.Meshes.Count.Should().Be(0);
        scene.Meshes.MaterialTotal.Should().Be(0);
        scene.PointLights.Count.Should().Be(0);
        scene.CameraCount.Should().Be(0);
        scene.Meshes.Capacity.Should().Be(capacity);
    }

    [Fact]
    public void SeesFromWhereTheCameraStands()
    {
        CameraProjection lens = CameraProjection.Perspective(60, 0.1f, 100);
        CameraSetup camera = CameraSetup.FromPose(lens, new Vector3(0, 0, 10), Quaternion.Identity);

        CameraView view = CameraView.Create(camera, 800, 600);
        Vector2 screen;
        bool ahead = view.TryProject(Vector3.Zero, new Vector2(800, 600), out screen);
        bool behind = view.TryProject(new Vector3(0, 0, 20), new Vector2(800, 600), out _);
        float depth = Vector4.Dot(new Vector4(0, 0, 4, 1), view.DepthAxis);

        ahead.Should().BeTrue();
        screen.X.Should().BeApproximately(400, 1e-3f);
        screen.Y.Should().BeApproximately(300, 1e-3f);
        behind.Should().BeFalse();
        depth.Should().BeApproximately(6, 1e-5f, "the point lies 6 units in front of the camera");
        view.ViewProjection.Should().Be(view.View * view.Projection);
    }

    [Fact]
    public void MovesAnOrthographicViewInWholePixels()
    {
        CameraProjection lens = CameraProjection.Orthographic(10, 0.1f, 100);
        CameraSetup camera = CameraSetup.FromPose(lens, new Vector3(0.013f, 0, 10), Quaternion.Identity);

        CameraView view = CameraView.Create(camera, 1000, 1000);

        float unitsPerPixel = 10f / 1000;
        float pixels = view.View.M41 / unitsPerPixel;
        pixels.Should().BeApproximately(MathF.Round(pixels), 1e-3f);
        view.View.M41.Should().BeApproximately(-0.01f, 1e-6f);
    }

    private static void Fill(RenderScene scene, in BoundingSphere bounds, MaterialHandle[] materials, in PointLight lamp)
    {
        for (int index = 0; index < 1000; index++)
        {
            int row = scene.Meshes.Add(index, Matrix4x4.Identity, Crate, bounds);
            scene.Meshes.SetMaterials(row, materials);
        }

        for (int index = 0; index < 100; index++)
        {
            scene.PointLights.Add(Vector3.Zero, lamp);
        }
    }
}
