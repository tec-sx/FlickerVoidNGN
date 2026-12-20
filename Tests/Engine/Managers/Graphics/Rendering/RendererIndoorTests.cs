using System;
using System.Numerics;

using AwesomeAssertions;

using Straylight.Engine.Managers.Graphics.Meshes;
using Straylight.Engine.Managers.Graphics.Rendering;
using Straylight.Engine.Managers.Graphics.Scene;

namespace Straylight.Engine.Managers.Graphics.Tests.Rendering;

public sealed class RendererIndoorTests : IDisposable
{
    private const int Middle = RendererTestsBuilder.Size / 2;

    private static readonly Vector4 Red = new Vector4(1, 0, 0, 1);
    private static readonly Vector4 Blue = new Vector4(0, 0, 1, 1);

    private readonly RendererTestsBuilder _builder = new RendererTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ScalesTheAmbientLightInsideIndoorVolumes()
    {
        Renderer renderer = BuildRedFloor();
        renderer.Mood.Ambient = 0.25f;
        int outside = RendererTestsBuilder.Red(MiddleOf(_builder.Render()));

        _builder.Scene.Indoors.Add(new Vector3(-2, -1, -2), new Vector3(2, 2, 2), 0.25f, 0);
        int inside = RendererTestsBuilder.Red(MiddleOf(_builder.Render()));

        inside.Should().BeGreaterThan(0, "a quarter of the ambient light still reaches inside");
        inside.Should().BeLessThan(outside * 3 / 4, "only a quarter of it does");
    }

    [Fact]
    public void ASurfaceJustOutsideAnIndoorVolumeAndFacingIntoItTakesItsLight()
    {
        Renderer renderer = BuildRedFloor();
        renderer.Mood.Ambient = 0.25f;
        int outside = RendererTestsBuilder.Red(MiddleOf(_builder.Render()));

        _builder.Scene.Indoors.Add(new Vector3(-2, 0.1f, -2), new Vector3(2, 2, 2), 0.25f, 0);
        int facing = RendererTestsBuilder.Red(MiddleOf(_builder.Render()));

        facing.Should().BeLessThan(outside * 3 / 4, "the floor stands under the room, as a door leaf in a wall's outer side stands outside it, and faces into it");
    }

    [Fact]
    public void ASurfaceJustInsideAnIndoorVolumeAndFacingOutOfItTakesTheOutsideLight()
    {
        Renderer renderer = BuildRedFloor();
        renderer.Mood.Ambient = 0.25f;
        int outside = RendererTestsBuilder.Red(MiddleOf(_builder.Render()));

        _builder.Scene.Indoors.Add(new Vector3(-2, -2, -2), new Vector3(2, 0.1f, 2), 0.25f, 0);
        int facing = RendererTestsBuilder.Red(MiddleOf(_builder.Render()));

        facing.Should().BeCloseTo(outside, 2, "the floor stands inside the room's top but faces out of it");
    }

    [Fact]
    public void CutsAwayWhatStandsInFrontOfTheCutaway()
    {
        BuildRedFloor();
        MeshHandle ceiling = _builder.AddFloorMesh("Ceiling", Blue);
        _builder.Place(ceiling, 2, new Vector3(0, 1, 0));
        uint[] covered = _builder.Render();

        int room = _builder.Scene.Indoors.Add(new Vector3(-1.5f, -0.5f, -1.5f), new Vector3(1.5f, 0.5f, 1.5f), 1, 0);
        _builder.Scene.Cutaway = room;
        uint[] cut = _builder.Render();

        uint before = MiddleOf(covered);
        uint after = MiddleOf(cut);
        RendererTestsBuilder.Blue(before).Should().BeGreaterThan(RendererTestsBuilder.Red(before), "the blue ceiling hides the room");
        RendererTestsBuilder.Red(after).Should().BeGreaterThan(RendererTestsBuilder.Blue(after), "the room shows through the ceiling in front of it");
    }

    [Fact]
    public void KeepsUncutMeshesInFrontOfTheCutaway()
    {
        BuildRedFloor();
        MeshHandle door = _builder.AddFloorMesh("Door", Blue);
        int row = _builder.Place(door, 2, new Vector3(0, 1, 0));
        _builder.Scene.Meshes.Flags[row] |= MeshFlags.Uncut;
        int room = _builder.Scene.Indoors.Add(new Vector3(-1.5f, -0.5f, -1.5f), new Vector3(1.5f, 0.5f, 1.5f), 1, 0);
        _builder.Scene.Cutaway = room;

        uint pixel = MiddleOf(_builder.Render());

        RendererTestsBuilder.Blue(pixel).Should().BeGreaterThan(RendererTestsBuilder.Red(pixel), "the door stays in front of the room, so the way in and out shows");
    }

    [Fact]
    public void MutesTheWorldOutsideTheCutaway()
    {
        BuildRedFloor();
        int room = _builder.Scene.Indoors.Add(new Vector3(4, -1, -1), new Vector3(6, 2, 1), 1, 1);
        _builder.Scene.Cutaway = room;

        uint pixel = MiddleOf(_builder.Render());

        RendererTestsBuilder.Red(pixel).Should().BeGreaterThan(0);
        RendererTestsBuilder.Green(pixel).Should().Be(RendererTestsBuilder.Red(pixel), "the world outside the room is greyed");
        RendererTestsBuilder.Blue(pixel).Should().Be(RendererTestsBuilder.Red(pixel));
    }

    [Fact]
    public void DrawsNoRainInsideIndoorVolumes()
    {
        Renderer renderer = _builder.Build();
        _builder.Scene.Indoors.Add(new Vector3(-50, -50, -50), new Vector3(50, 50, 50), 1, 0);
        uint[] dry = _builder.Render();

        renderer.Mood.Rain = 1;
        uint[] pixels = _builder.Render();

        pixels.Should().Equal(dry);
    }

    [Fact]
    public void DrawsAFrameWithACutawayLikeTheLastWithoutAllocating()
    {
        BuildRedFloor();
        _builder.Scene.Indoors.Add(new Vector3(-2, -1, -2), new Vector3(2, 2, 2), 0.5f, 0);
        int room = _builder.Scene.Indoors.Add(new Vector3(-1.5f, -0.5f, -1.5f), new Vector3(1.5f, 0.5f, 1.5f), 1, 0.5f);
        _builder.Scene.Cutaway = room;
        _builder.RenderFrames(3);

        long allocated = _builder.MeasureRender();

        allocated.Should().Be(0);
    }

    /// <summary>The red floor under the camera, lit by the ambient light alone.</summary>
    private Renderer BuildRedFloor()
    {
        Renderer renderer = _builder.Build();
        renderer.Mood.SunIntensity = 0;
        renderer.Mood.MoonIntensity = 0;
        MeshHandle floor = _builder.AddFloorMesh("Floor", Red);
        _builder.Place(floor, 1, Vector3.Zero);
        return renderer;
    }

    private static uint MiddleOf(uint[] pixels)
    {
        return RendererTestsBuilder.Pixel(pixels, Middle, Middle);
    }
}
