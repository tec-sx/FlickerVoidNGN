using System.Numerics;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Graphics.Buffers;
using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Rendering;
using Straylight.Engine.Graphics.Rendering.Lights;
using Straylight.Engine.Graphics.Rendering.Probes;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Graphics.Textures;

namespace Straylight.Engine.Graphics.Tests.Rendering;

public sealed class RendererProbeTests : IDisposable
{
    private const int Middle = RendererTestsBuilder.Size / 2;

    // The floor's column three quarters of a unit right of the middle, beside the red wall at x = 1.
    private const int BesideTheWall = 44;

    private readonly RendererTestsBuilder _builder = new RendererTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void BouncesALitWallsColourOntoTheFloor()
    {
        Renderer renderer = _builder.Build();
        _builder.TraceRays();
        PlaceRoom(renderer);

        uint[] pixels = _builder.RenderFrames(8);

        uint pixel = RendererTestsBuilder.Pixel(pixels, BesideTheWall, Middle);
        renderer.Context.TracesProbes.Should().BeTrue();
        RendererTestsBuilder.Red(pixel).Should().BeGreaterThan(10, "the sunlit red wall beside it lights the floor, which no light reaches straight");
        RendererTestsBuilder.Green(pixel).Should().Be(0, "nothing green lights the room");
    }

    [Fact]
    public void LeavesTheFloorDarkWithoutProbes()
    {
        Renderer renderer = _builder.Build();
        _builder.TraceRays();
        renderer.Probes = false;
        PlaceRoom(renderer);

        uint[] pixels = _builder.RenderFrames(2);

        uint pixel = RendererTestsBuilder.Pixel(pixels, BesideTheWall, Middle);
        renderer.Context.HasProbes.Should().BeFalse();
        RendererTestsBuilder.Red(pixel).Should().Be(0);
    }

    [Fact]
    public void LightsWithNoProbesWithoutRaysOrABake()
    {
        Renderer renderer = _builder.Build();
        PlaceRoom(renderer);

        _builder.Render();

        renderer.Context.HasProbes.Should().BeFalse("nothing traces the probes and none were baked");
    }

    [Fact]
    public void BakesThroughRaysWhatTheLiveProbesSettleOn()
    {
        Renderer renderer = _builder.Build();
        _builder.TraceRays();
        PlaceRoom(renderer);
        IrradianceProbes baked;
        using (IrradianceBaker baker = new IrradianceBaker(_builder.Graphics))
        {
            CopyMood(renderer.Mood, baker.Renderer.Mood);
            baked = baker.Bake(_builder.Scene, 0, 3);
        }

        // The baked picture is drawn without rays, so without their occlusion: the live one leaves it out too.
        renderer.Mood.AmbientOcclusion = 0;
        uint[] live = _builder.RenderFrames(48);
        _builder.Scene.ProbeVolumes.Baked[0] = baked;
        renderer.RayTracing = false;
        uint[] lit = _builder.Render();

        int liveRed = RendererTestsBuilder.Red(RendererTestsBuilder.Pixel(live, BesideTheWall, Middle));
        int bakedRed = RendererTestsBuilder.Red(RendererTestsBuilder.Pixel(lit, BesideTheWall, Middle));
        renderer.Context.HasProbes.Should().BeTrue("the volume has baked probes");
        bakedRed.Should().BeGreaterThan(10);
        int tolerance = Math.Max(3, bakedRed / 10);
        liveRed.Should().BeCloseTo(bakedRed, (uint)tolerance, "the bake traces the same rays the live probes do");
    }

    [Fact]
    public void ABigVolumesProbesTakeTurns()
    {
        Renderer renderer = _builder.Build();
        _builder.TraceRays();
        PlaceRoom(renderer);
        _builder.Scene.ProbeVolumes.Center[0] = Vector3.Zero;
        _builder.Scene.ProbeVolumes.Size[0] = new Vector3(0.5f, 1, 0.5f);
        _builder.Scene.ProbeVolumes.CountX[0] = 33;
        _builder.Scene.ProbeVolumes.CountZ[0] = 32;
        IrradianceProbes grid = new IrradianceProbes(33, 2, 32);
        int first = grid.GetIndex(16, 1, 16);
        int last = grid.GetIndex(16, 1, 31);

        _builder.Render();
        IrradianceProbes one = ReadLive(renderer);
        _builder.Render();
        IrradianceProbes two = ReadLive(renderer);

        Reach(one, first).Should().BeLessThan(1, "the probe above the floor sees it");
        Reach(one, last).Should().Be(1, "a frame traces " + ProbePass.MostTraced + " probes at most");
        Reach(two, last).Should().BeLessThan(1);
        Reach(two, first).Should().Be(Reach(one, first), "the second frame traced the probes left");
    }

    // How far the probe sees on average, as a share of its reach.
    private static float Reach(IrradianceProbes probes, int probe)
    {
        int texels = probes.Distances.Length / probes.Probes.Length;
        float sum = 0;
        for (int texel = 0; texel < texels; texel++)
        {
            sum += probes.Distances[(probe * texels) + texel].X;
        }

        return sum / texels;
    }

    [Fact]
    public void LightsWithAnotherRenderersLiveProbes()
    {
        Renderer renderer = _builder.Build();
        _builder.TraceRays();
        PlaceRoom(renderer);
        _builder.RenderFrames(8);
        using Renderer preview = _builder.Graphics.CreateRenderer(PixelFormat.Rgba8UNorm);
        CopyMood(renderer.Mood, preview.Mood);
        preview.RayTracing = false;
        preview.ProbesFrom = renderer;

        uint[] pixels = _builder.RenderWith(preview);

        uint pixel = RendererTestsBuilder.Pixel(pixels, BesideTheWall, Middle);
        preview.Context.HasProbes.Should().BeTrue();
        RendererTestsBuilder.Red(pixel).Should().BeGreaterThan(10, "the preview lights with the probes the game view traces");
    }

    [Fact]
    public void LightsWithoutAVolumeWhoseCountsDifferFromItsBakedProbesAndSaysSoOnce()
    {
        Renderer renderer = _builder.Build();
        PlaceRoom(renderer);
        _builder.Scene.ProbeVolumes.Baked[0] = new IrradianceProbes(2, 2, 2);

        _builder.Render();
        _builder.Render();
        _builder.Render();

        renderer.Context.HasProbes.Should().BeFalse("a volume of 4 by 2 by 4 probes can't light with 2 by 2 by 2 baked ones");
        _builder.CountLogged(LogLevel.Warning, "bake it again").Should().Be(1);
    }

    [Theory]
    [InlineData(float.NaN, 1f, 4)]
    [InlineData(2f, 0f, 4)]
    [InlineData(2f, -1f, 4)]
    [InlineData(float.PositiveInfinity, 1f, 4)]
    [InlineData(2f, 1f, 0)]
    [InlineData(2f, 1f, -3)]
    public void LightsWithoutAVolumeWhoseNumbersAreNone(float width, float height, int countX)
    {
        Renderer renderer = _builder.Build();
        _builder.TraceRays();
        PlaceRoom(renderer);
        ProbeVolumes volumes = _builder.Scene.ProbeVolumes;
        volumes.Size[0] = new Vector3(width, height, 2);
        volumes.CountX[0] = countX;
        volumes.Baked[0] = new IrradianceProbes(4, 2, 4);

        Action draw = () => _builder.RenderFrames(2);

        draw.Should().NotThrow();
        renderer.Context.HasProbes.Should().BeFalse("a volume without a size or a count of probes holds no probes to light with");
    }

    /// <summary>
    /// The white floor, a red wall standing at its east edge facing west, lit by a sun shining east that no floor faces, and a
    /// volume of 4 by 2 by 4 probes over the floor; no ambient light, so all else is dark.
    /// </summary>
    private IrradianceProbes ReadLive(Renderer renderer)
    {
        GraphicsDevice device = _builder.Graphics.Device;
        IrradianceProbes probes = new IrradianceProbes(33, 2, 32);
        BufferDescription description = new BufferDescription(probes.ByteCount, BufferUsage.CopyDestination, MemoryLocation.Readback);
        using GpuBuffer readback = device.CreateBuffer(description);
        using CommandList commands = device.CreateCommandList();
        commands.Begin();
        renderer.ProbePass.CopyProbes(commands, readback);
        commands.End();
        device.Submit(commands);
        device.WaitIdle();
        byte[] bytes = new byte[probes.ByteCount];
        readback.Read(bytes);
        probes.ReadFrom(bytes);
        return probes;
    }

    private void PlaceRoom(Renderer renderer)
    {
        renderer.Mood.SunDirection = Vector3.UnitX;
        renderer.Mood.Ambient = 0;
        renderer.Mood.MoonIntensity = 0;
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        MeshHandle red = _builder.AddFloorMesh("Red", new Vector4(1, 0, 0, 1));
        _builder.Place(floor, 1, Vector3.Zero);
        Matrix4x4 sized = Matrix4x4.CreateScale(0.5f);
        Matrix4x4 standing = Matrix4x4.CreateRotationZ(MathF.PI / 2);
        Matrix4x4 moved = Matrix4x4.CreateTranslation(1, 0.5f, 0);
        Matrix4x4 stood = sized * standing;
        Matrix4x4 world = stood * moved;
        _builder.Place(red, 2, world);
        _builder.Scene.ProbeVolumes.Add(1, new Vector3(0, 0.5f, 0), new Vector3(2, 1, 2), 4, 2, 4);
    }

    private static void CopyMood(LightingMood from, LightingMood to)
    {
        to.SunDirection = from.SunDirection;
        to.Ambient = from.Ambient;
        to.MoonIntensity = from.MoonIntensity;
    }
}
