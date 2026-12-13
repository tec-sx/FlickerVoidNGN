using System;
using System.Numerics;

using AwesomeAssertions;

using Straylight.Engine.Managers.Graphics.Cameras;
using Straylight.Engine.Managers.Graphics.Materials;
using Straylight.Engine.Managers.Graphics.Meshes;
using Straylight.Engine.Managers.Graphics.Rendering;
using Straylight.Engine.Managers.Graphics.Scene;

namespace Straylight.Engine.Managers.Graphics.Tests.Rendering;

public sealed class RendererTests : IDisposable
{
    private const int Middle = RendererTestsBuilder.Size / 2;
    private const int Corner = 4;

    private readonly RendererTestsBuilder _builder = new RendererTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ClearsTheTargetWithoutACamera()
    {
        _builder.Build();
        _builder.Scene.CameraCount = 0;

        uint[] pixels = _builder.Render();

        RendererTestsBuilder.Pixel(pixels, Middle, Middle).Should().Be(0xFF000000u);
    }

    [Fact]
    public void LightsAMeshTheSunShinesOn()
    {
        Renderer renderer = _builder.Build();
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero);

        uint[] sunny = _builder.Render();
        renderer.Mood.SunIntensity = 0;
        renderer.Mood.MoonIntensity = 0;
        uint[] shaded = _builder.Render();

        uint lit = RendererTestsBuilder.Pixel(sunny, Middle, Middle);
        uint ambient = RendererTestsBuilder.Pixel(shaded, Middle, Middle);
        uint empty = RendererTestsBuilder.Pixel(sunny, Corner, Corner);
        RendererTestsBuilder.Red(lit).Should().BeGreaterThan(RendererTestsBuilder.Red(ambient) + 40, "the sun shines straight down on the white floor");
        RendererTestsBuilder.Red(ambient).Should().BeGreaterThan(20, "the ambient light still shows it");
        RendererTestsBuilder.Red(lit).Should().Be(RendererTestsBuilder.Green(lit), "white lit by white stays grey");
        RendererTestsBuilder.Red(empty).Should().BeLessThan(20, "nothing stands at the corners of the view");
    }

    [Fact]
    public void LightsOnlyWhatAPointLightReaches()
    {
        Renderer renderer = _builder.Build();
        renderer.Mood.SunIntensity = 0;
        renderer.Mood.MoonIntensity = 0;
        renderer.Mood.Ambient = 0;
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero);
        PointLight lamp = PointLight.Default();
        lamp.Color = new Vector3(1, 0.5f, 0.25f);
        lamp.Intensity = 4;
        lamp.Range = 1;
        _builder.Scene.PointLights.Add(new Vector3(0.8f, 0.3f, 0), lamp);

        uint[] pixels = _builder.Render();

        uint near = RendererTestsBuilder.Pixel(pixels, 44, Middle);
        uint far = RendererTestsBuilder.Pixel(pixels, 20, Middle);
        RendererTestsBuilder.Red(near).Should().BeGreaterThan(60, "the lamp hangs just above this side of the floor");
        RendererTestsBuilder.Red(near).Should().BeGreaterThan(RendererTestsBuilder.Blue(near), "its light is warm");
        RendererTestsBuilder.Red(far).Should().BeLessThan(10, "the lamp's light ends 1 unit from it");
        renderer.Context.LightCount.Should().Be(1);
    }

    [Fact]
    public void DrawsAPartWithItsMastersMaterial()
    {
        Renderer renderer = _builder.Build();
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        int row = _builder.Place(floor, 1, Vector3.Zero);
        MaterialHandle wood = _builder.Graphics.Materials.Load("Engine/Rendering/Materials/Wood.fvmat");
        MaterialHandle[] materials = new MaterialHandle[] { wood };
        _builder.Scene.Meshes.SetMaterials(row, materials);

        uint[] pixels = _builder.Render();

        uint lit = RendererTestsBuilder.Pixel(pixels, Middle, Middle);
        renderer.Context.Draws.Master[0].Should().Be(_builder.Graphics.Materials.GetMaster(wood));
        RendererTestsBuilder.Red(lit).Should().BeGreaterThan(RendererTestsBuilder.Blue(lit) + 20, "wood is tinted brown");
    }

    [Fact]
    public void FillsWhatTheSceneLeavesEmptyWithTheSky()
    {
        Renderer renderer = _builder.Build();
        _builder.LookAhead();

        uint[] black = _builder.Render();
        renderer.Sky = true;
        uint[] sky = _builder.Render();

        uint top = RendererTestsBuilder.Pixel(sky, Middle, Corner);
        uint bottom = RendererTestsBuilder.Pixel(sky, Middle, RendererTestsBuilder.Size - Corner);
        RendererTestsBuilder.Pixel(black, Middle, Corner).Should().Be(0u, "the sky is off by default, leaving the background clear");
        RendererTestsBuilder.Blue(top).Should().BeGreaterThan(RendererTestsBuilder.Red(top), "the zenith is blue");
        RendererTestsBuilder.Blue(top).Should().BeGreaterThan(RendererTestsBuilder.Blue(bottom), "the ground under the horizon is darker");
    }

    [Fact]
    public void CullsMeshesOutsideTheView()
    {
        Renderer renderer = _builder.Build();
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, new Vector3(100, 0, 0));
        _builder.Place(floor, 2, Vector3.Zero);

        _builder.Render();

        renderer.Context.VisibleMeshes.ToArray().Should().Equal(1);
        renderer.Context.Draws.Count.Should().Be(1);
        renderer.Context.Draws.Row[0].Should().Be(1);
    }

    [Fact]
    public void DrawsASmallMeshAtACoarserLevel()
    {
        Renderer renderer = _builder.Build();
        MeshHandle floor = _builder.AddFloorMesh("Floor", true);
        _builder.Place(floor, 1, Vector3.Zero);

        _builder.Render();
        int near = renderer.Context.Draws.Part[0];
        _builder.Lens = CameraProjection.Orthographic(400, 0.1f, 50);
        _builder.AddCamera();
        _builder.Render();
        int far = renderer.Context.Draws.Part[0];

        near.Should().Be(0, "the floor fills half the view");
        far.Should().Be(1, "the floor is a speck in a view 400 units across");
        renderer.Context.Draws.Count.Should().Be(1);
    }

    [Fact]
    public void KeepsWhereAMeshStoodTheFrameBefore()
    {
        Renderer renderer = _builder.Build();
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        int row = _builder.Place(floor, 7, Vector3.Zero);

        _builder.Render();
        Matrix4x4 first = renderer.Context.PreviousWorlds[row];
        Matrix4x4 moved = Matrix4x4.CreateTranslation(0.5f, 0, 0);
        _builder.Scene.Meshes.World[row] = moved;
        _builder.Render();
        Matrix4x4 second = renderer.Context.PreviousWorlds[row];

        first.Should().Be(Matrix4x4.Identity, "the first frame has nothing before it");
        second.Should().Be(Matrix4x4.Identity, "the floor stood at the origin the frame before");
    }

    [Fact]
    public void DrawsAFrameLikeTheLastWithoutAllocating()
    {
        Renderer renderer = _builder.Build();
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero);
        PointLight lamp = PointLight.Default();
        _builder.Scene.PointLights.Add(new Vector3(0, 1, 0), lamp);
        for (int frame = 0; frame < 4; frame++)
        {
            _builder.Render();
        }

        long allocated = _builder.MeasureRender();

        allocated.Should().Be(0, "a frame like the last reuses everything it made");
    }
}
