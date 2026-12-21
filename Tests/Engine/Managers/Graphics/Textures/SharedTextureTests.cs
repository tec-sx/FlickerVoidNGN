using System;
using System.Numerics;

using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Textures;

namespace Straylight.Engine.Managers.Graphics.Tests.Textures;

public sealed class SharedTextureTests : IDisposable
{
    private readonly SharedTextureTestsBuilder _builder = new SharedTextureTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ExportsItsMemoryAndSemaphoresAsHandles()
    {
        using GraphicsDevice device = _builder.BuildDevice();
        using SharedTexture shared = SharedTextureTestsBuilder.CreateSharedTexture(device);

        SharedHandles handles = shared.Export();

        ((long)handles.Memory).Should().BePositive();
        ((long)handles.Ready).Should().BePositive();
        ((long)handles.Released).Should().BePositive();
        handles.MemorySize.Should().BeGreaterThanOrEqualTo(SharedTextureTestsBuilder.Width * SharedTextureTestsBuilder.Height * 4);
    }

    [Fact]
    public void RendersAFrameBetweenBeginAndEnd()
    {
        using GraphicsDevice device = _builder.BuildDevice();
        using SharedTexture shared = SharedTextureTestsBuilder.CreateSharedTexture(device);
        Vector4 green = new Vector4(0, 1, 0, 1);

        shared.BeginFrame();
        using (CommandList commands = device.CreateCommandList())
        {
            commands.Begin();
            commands.Barrier(shared.Texture, ResourceState.RenderTarget);
            ColorTarget[] colors = new ColorTarget[] { new ColorTarget(shared.Texture, LoadAction.Clear, green) };
            commands.BeginRendering(colors);
            commands.EndRendering();
            commands.End();
            device.Submit(commands);
        }

        uint[] pixels = GraphicsDeviceTestsBuilder.ReadPixels(device, shared.Texture);
        shared.EndFrame();
        device.WaitIdle();

        uint expected = GraphicsDeviceTestsBuilder.Rgba(0, 255, 0, 255);
        pixels.Should().AllBeEquivalentTo(expected);
    }

    [Fact]
    public void BeginsItsFirstFramesWhileNoReleaseIsOverdue()
    {
        using GraphicsDevice device = _builder.BuildDevice();
        using SharedTexture shared = SharedTextureTestsBuilder.CreateSharedTexture(device);

        bool first = shared.BeginFrame();

        first.Should().BeTrue("nothing was handed over yet, so nothing is waited for");
        shared.ReleaseLimit.Should().Be(TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void RefusesToEndAFrameItHasNotBegun()
    {
        using GraphicsDevice device = _builder.BuildDevice();
        using SharedTexture shared = SharedTextureTestsBuilder.CreateSharedTexture(device);

        Action end = shared.EndFrame;

        end.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void RefusesToEndAFrameUnlessTheTextureIsInTheCopySourceState()
    {
        using GraphicsDevice device = _builder.BuildDevice();
        using SharedTexture shared = SharedTextureTestsBuilder.CreateSharedTexture(device);
        shared.BeginFrame();
        using CommandList commands = device.CreateCommandList();
        commands.Begin();
        commands.Barrier(shared.Texture, ResourceState.RenderTarget);
        commands.End();
        device.Submit(commands);

        Action end = shared.EndFrame;

        end.Should().Throw<InvalidOperationException>();
        device.WaitIdle();
    }
}
