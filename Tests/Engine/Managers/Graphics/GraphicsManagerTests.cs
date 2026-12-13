using System.Numerics;

using Straylight.Engine.Managers.Graphics.Commands;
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
}
