using System.Numerics;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Meshes;
using Straylight.Engine.Managers.Graphics.Rendering;
using Straylight.Engine.Managers.Graphics.Scene;
using Straylight.Engine.Managers.Graphics.Textures;

namespace Straylight.Engine.Managers.Graphics.Tests;

public sealed class GraphicsManagerTests : IDisposable
{
    private readonly GraphicsManagerTestsBuilder _builder = new GraphicsManagerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void RecordsFramesOffScreenWithoutAWindow()
    {
        GraphicsManager graphics = _builder.Build();

        for (int frame = 0; frame < 4; frame++)
        {
            CommandList? commands = graphics.BeginFrame(out GpuTexture? target);
            commands.Should().NotBeNull();
            target.Should().BeNull();
            graphics.EndFrame();
        }

        graphics.Window.Should().BeNull();
        graphics.Swapchain.Should().BeNull();
        graphics.WindowSettings.Should().BeNull();
        graphics.Info.AdapterName.Should().Be(graphics.Device.AdapterName);
    }

    [Fact]
    public void DrawsFramesIntoItsWindowsBackBuffers()
    {
        GraphicsManager graphics = _builder.WithHiddenWindow(64, 32).Build();

        for (int frame = 0; frame < 5; frame++)
        {
            CommandList? commands = graphics.BeginFrame(out GpuTexture? target);
            commands.Should().NotBeNull();
            target.Should().NotBeNull();
            commands!.Barrier(target!, ResourceState.RenderTarget);
            ColorTarget[] colors = new ColorTarget[] { new ColorTarget(target!, LoadAction.Clear, new Vector4(frame / 4f, 0, 0, 1)) };
            commands.BeginRendering(colors);
            commands.EndRendering();
            graphics.EndFrame();
        }

        graphics.Swapchain!.Width.Should().Be(64);
        graphics.Swapchain.Height.Should().Be(32);
    }

    [Fact]
    public void BeginsNoFrameWhileTheWindowHasNoBackBufferToGive()
    {
        GraphicsManager graphics = _builder.WithHiddenWindow(64, 32).Build();

        graphics.Swapchain!.AnswerAcquire(Silk.NET.Vulkan.Result.ErrorOutOfDateKhr, 2);
        CommandList? dragged = graphics.BeginFrame(out GpuTexture? none);
        CommandList? commands = graphics.BeginFrame(out GpuTexture? target);

        dragged.Should().BeNull("the swapchain was out of date again right after it was made anew");
        none.Should().BeNull();
        commands.Should().NotBeNull("the frame after has a back buffer");
        target.Should().NotBeNull();
        commands!.Barrier(target!, ResourceState.RenderTarget);
        graphics.EndFrame();
        _builder.CountLogged(LogLevel.Warning, "surface").Should().Be(0, "nothing was lost");
    }

    [Fact]
    public void SaysOnceThatTheWindowsSurfaceWasLostAndDrawsAgainOnANewOne()
    {
        GraphicsManager graphics = _builder.WithHiddenWindow(64, 32).Build();

        graphics.Swapchain!.AnswerAcquire(Silk.NET.Vulkan.Result.ErrorSurfaceLostKhr, 1);
        CommandList? lost = graphics.BeginFrame(out GpuTexture? none);
        CommandList? commands = graphics.BeginFrame(out GpuTexture? target);

        lost.Should().BeNull();
        none.Should().BeNull();
        commands.Should().NotBeNull("the surface was made anew");
        commands!.Barrier(target!, ResourceState.RenderTarget);
        graphics.EndFrame();
        graphics.Swapchain.SurfacesMade.Should().Be(2);
        _builder.CountLogged(LogLevel.Warning, "The window's surface was lost").Should().Be(1);
    }

    [Fact]
    public void FollowsTheWindowSizeTheSettingsAskFor()
    {
        GraphicsManager graphics = _builder.WithHiddenWindow(64, 32).Build();
        List<Windowing.WindowSize> sizes = new List<Windowing.WindowSize>();
        graphics.Resized += sizes.Add;

        _builder.Configuration.Execute("window.Size 96x40");
        graphics.Window!.PumpEvents();
        graphics.BeginFrame(out GpuTexture? target);
        target!.Description.Width.Should().Be(96);
        target.Description.Height.Should().Be(40);
        graphics.EndFrame();

        sizes.Should().Contain(new Windowing.WindowSize(96, 40));
        graphics.Window.Size.Should().Be(new Windowing.WindowSize(96, 40));
    }

    [Fact]
    public void HoldsTheRendererVariablesInTheConfiguration()
    {
        GraphicsManager graphics = _builder.Build();

        _builder.Configuration.FindVariable("r.RayTracing").Should().BeSameAs(graphics.Settings.RayTracing);
        graphics.Settings.VSync.Boolean.Should().BeFalse("the options asked for no v-sync");
    }

    [Fact]
    public void WaitsForTheDisplayAsTheSettingsSay()
    {
        _builder.Configuration.Apply("{ \"r.VSync\": true }");
        GraphicsManager graphics = _builder.WithHiddenWindow(64, 32).Build();
        bool opened = graphics.Swapchain!.VSync;

        _builder.Configuration.Execute("r.VSync false");

        opened.Should().BeTrue("the settings file asked for v-sync before the window opened");
        graphics.Swapchain.VSync.Should().BeFalse();
    }

    [Fact]
    public unsafe void LimitsTheFramesAsTheSettingsSayAndToFewerWhileTheWindowIsBehind()
    {
        GraphicsManager graphics = _builder.WithHiddenWindow(64, 32).Build();
        int unlimited = graphics.MaxFrameRate;
        _builder.Configuration.Execute("r.MaxFps 30");
        int set = graphics.MaxFrameRate;
        _builder.Configuration.Execute("r.MaxFps 200");

        using Silk.NET.SDL.Sdl sdl = Silk.NET.SDL.Sdl.GetApi();
        Silk.NET.SDL.Event lost = default;
        lost.Type = (uint)Silk.NET.SDL.EventType.Windowevent;
        lost.Window.Event = (byte)Silk.NET.SDL.WindowEventID.FocusLost;
        sdl.PushEvent(&lost);
        graphics.Window!.PumpEvents();

        unlimited.Should().Be(0);
        set.Should().Be(30);
        graphics.MaxFrameRate.Should().Be(GraphicsManager.BackgroundFrameRate);
        _builder.Configuration.Execute("r.MaxFps 30");
        graphics.MaxFrameRate.Should().Be(30);
    }

    [Fact]
    public void ReadsBakedProbesThroughTheResourceManager()
    {
        IrradianceProbes baked = new IrradianceProbes(2, 1, 1);
        Array.Fill(baked.Distances, new Vector2(0.25f, 0.5f));
        MemoryStream stream = new MemoryStream();
        baked.Save(stream);
        _builder.Files.Add("Probes/Inn.slprobes", stream.ToArray());
        _builder.Build();

        IrradianceProbes loaded = _builder.Resources.Load<IrradianceProbes>("Probes/Inn.slprobes");

        loaded.CountX.Should().Be(2);
        loaded.Distances.Should().Equal(baked.Distances);
    }

    [Theory]
    [InlineData(-1, 1, 1)]
    [InlineData(2000, 2000, 2000)]
    public void GivesABakedProbesFileWithDamagedCountsAsItsProblem(int countX, int countY, int countZ)
    {
        IrradianceProbes baked = new IrradianceProbes(1, 1, 1);
        MemoryStream stream = new MemoryStream();
        baked.Save(stream);
        byte[] file = stream.ToArray();
        BitConverter.TryWriteBytes(new Span<byte>(file, 8, 4), countX);
        BitConverter.TryWriteBytes(new Span<byte>(file, 12, 4), countY);
        BitConverter.TryWriteBytes(new Span<byte>(file, 16, 4), countZ);
        _builder.Files.Add("Probes/Damaged.slprobes", file);
        _builder.Build();

        IrradianceProbes? loaded;
        string? problem;
        bool found = _builder.Resources.TryLoad<IrradianceProbes>("Probes/Damaged.slprobes", out loaded, out problem);

        found.Should().BeFalse();
        loaded.Should().BeNull();
        problem.Should().StartWith("Probes/Damaged.slprobes:");
    }

    [Fact]
    public void LoadsNothingOnceItIsDisposed()
    {
        _builder.Files.Add("Crate.slmodel", new byte[] { 1, 2, 3, 4 });
        GraphicsManager graphics = _builder.Build();
        graphics.Dispose();

        Mesh? mesh;
        string? problem;
        bool loaded = _builder.Resources.TryLoad<Mesh>("Crate.slmodel", out mesh, out problem);

        loaded.Should().BeFalse();
        problem.Should().Contain("graphics manager");
    }

    [Fact]
    public void RefusesAFrameThatWasNotBegunOrOneBegunTwice()
    {
        GraphicsManager graphics = _builder.Build();

        Action endFirst = graphics.EndFrame;
        endFirst.Should().Throw<InvalidOperationException>();
        graphics.BeginFrame(out GpuTexture? _);
        Action beginAgain = () => graphics.BeginFrame(out GpuTexture? _);
        beginAgain.Should().Throw<InvalidOperationException>();
        graphics.EndFrame();
    }

    [Fact]
    public void ALostDeviceIsToldOnceAndBeginsNoMoreFrames()
    {
        GraphicsManager graphics = _builder.Build();
        _builder.ExpectError("The graphics device was lost");
        Renderer renderer = graphics.CreateRenderer(PixelFormat.Rgba8UNorm);
        graphics.BeginFrame(out GpuTexture? _);
        graphics.EndFrame();
        graphics.Device.WaitIdle();
        bool before = graphics.IsDeviceLost;

        graphics.Device.MarkLost("VK_ERROR_DEVICE_LOST", "submitting a frame");
        graphics.Device.MarkLost("VK_ERROR_DEVICE_LOST", "showing a frame");
        CommandList? commands = graphics.BeginFrame(out GpuTexture? target);
        Action draw = () => renderer.Render(null!, new RenderScene(), null!);
        Action wait = graphics.Device.WaitIdle;

        before.Should().BeFalse();
        graphics.IsDeviceLost.Should().BeTrue();
        commands.Should().BeNull("no frame begins on a lost device");
        target.Should().BeNull();
        draw.Should().NotThrow("a renderer draws nothing on a lost device");
        wait.Should().NotThrow("nobody waits for a lost device");
        graphics.Device.LostReason.Should().StartWith("The graphics device was lost (VK_ERROR_DEVICE_LOST) while submitting a frame. ");
        _builder.CountLogged(LogLevel.Error, "The graphics device was lost").Should().Be(1);
        renderer.Dispose();
    }

    [Fact]
    public void AGpuThatDoesNotFinishInTimeIsTakenForLost()
    {
        GraphicsManager graphics = _builder.Build();
        _builder.ExpectError("The graphics device was lost");
        GraphicsDevice device = graphics.Device;
        device.WaitIdle();
        device.WaitTimeout = TimeSpan.FromMilliseconds(50);
        ulong never = device.SubmittedValue + 1;

        Action wait = () => device.WaitFor(never);

        GraphicsException thrown = wait.Should().Throw<GraphicsException>().Which;
        thrown.IsDeviceLost.Should().BeTrue();
        thrown.ResultName.Should().Be("VK_TIMEOUT");
        device.IsLost.Should().BeTrue();
        device.LostReason.Should().StartWith("The graphics device was lost (the GPU did not finish in 0.05 s) while waiting for it. ");
        graphics.BeginFrame(out GpuTexture? _).Should().BeNull();
    }

    [Fact]
    public void WaitsTenSecondsForTheGpuAndTwoMinutesForAProcessorInItsPlace()
    {
        GraphicsManager graphics = _builder.Build();
        double seconds = 10;
        if (graphics.Device.AdapterName.Contains("llvmpipe", StringComparison.Ordinal))
        {
            seconds = 120;
        }

        graphics.Device.WaitTimeout.TotalSeconds.Should().Be(seconds);
    }
}
