using System;

using AwesomeAssertions;

using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Meshes;
using Straylight.Engine.Managers.Graphics.Rendering;

namespace Straylight.Engine.Managers.Graphics.Tests.Rendering;

public sealed class RendererProfileTests : IDisposable
{
    private readonly RendererTestsBuilder _builder = new RendererTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ProfilesEachStepOnceAWindowIsOver()
    {
        Renderer renderer = BuildFloor();
        renderer.Profiling = true;
        renderer.Profile.Window = 4;
        _builder.RenderFrames(3);
        int early = renderer.Profile.Count;

        _builder.Render();

        RenderProfile profile = renderer.Profile;
        early.Should().Be(0);
        profile.Windows.Should().Be(1);
        string[] names = profile.Names.ToArray();
        names.Should().Contain(new string[] { "Setup", "Culling", "Draws", "Frame data", "Geometry", "Lighting", "Post", "Outlines" });
        names.Should().Contain("Screen shadows", "rays are off, so the screen traces shadows");
        profile.FrameCpuMilliseconds.Should().BeGreaterThan(0);
        int geometry = Array.IndexOf(names, "Geometry");
        profile.CpuMilliseconds[geometry].Should().BeGreaterThan(0);
        if ((_builder.Graphics.Device.Features & GraphicsFeatures.Timestamps) != 0)
        {
            profile.FrameGpuMilliseconds.Should().BeGreaterThan(0);
            profile.GpuMilliseconds[geometry].Should().BeGreaterThan(0);
            profile.FrameGpuMilliseconds.Should().BeGreaterThanOrEqualTo(profile.GpuMilliseconds[geometry]);
        }
    }

    [Fact]
    public void TimesNothingWithoutProfiling()
    {
        Renderer renderer = BuildFloor();
        renderer.Profile.Window = 1;

        _builder.RenderFrames(3);

        renderer.Profile.Windows.Should().Be(0);
        renderer.Profile.Count.Should().Be(0);
    }

    [Fact]
    public void ProfilesAnAddedPassByItsNameWithItsOwnTimerUnderIt()
    {
        Renderer renderer = BuildFloor();
        TimedTestPass pass = new TimedTestPass();
        renderer.AddPass(pass);
        renderer.Profiling = true;
        renderer.Profile.Window = 3;

        _builder.RenderFrames(3);

        string[] names = renderer.Profile.Names.ToArray();
        int grid = Array.IndexOf(names, "Grid");
        grid.Should().BeGreaterThan(Array.IndexOf(names, "Outlines"), "added passes run after the built-in ones");
        if ((_builder.Graphics.Device.Features & GraphicsFeatures.Timestamps) != 0)
        {
            names[grid + 1].Should().Be(TimedTestPass.Inner);
            renderer.Profile.Depths[grid + 1].Should().Be(1);
        }
    }

    [Fact]
    public void DrawsAProfiledFrameLikeTheLastWithoutAllocating()
    {
        Renderer renderer = BuildFloor();
        renderer.AddPass(new TimedTestPass());
        renderer.Profiling = true;
        renderer.Profile.Window = 2;
        _builder.RenderFrames(4);

        long first = _builder.MeasureRender();
        long second = _builder.MeasureRender();

        first.Should().Be(0);
        second.Should().Be(0, "one of the two frames ends a window and publishes it");
    }

    private Renderer BuildFloor()
    {
        Renderer renderer = _builder.Build();
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, System.Numerics.Vector3.Zero);
        return renderer;
    }
}
