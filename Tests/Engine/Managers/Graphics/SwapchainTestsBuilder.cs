using System.Numerics;

using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Presentation;
using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Engine.Managers.Graphics.Windowing;

namespace Straylight.Engine.Managers.Graphics.Tests;

/// <summary>
/// Creates the device under test like <see cref="GraphicsDeviceTestsBuilder"/>, opens a hidden window and a swapchain for it,
/// and renders frames that are read back before they are presented. Skips the test when the machine has no display.
/// </summary>
internal sealed class SwapchainTestsBuilder : IDisposable
{
    public const int WindowWidth = 64;
    public const int WindowHeight = 32;

    private readonly GraphicsDeviceTestsBuilder _deviceBuilder;
    private Window? _window;

    public SwapchainTestsBuilder()
    {
        _deviceBuilder = new GraphicsDeviceTestsBuilder();
    }

    public GraphicsDevice Build()
    {
        return _deviceBuilder.Build();
    }

    public Swapchain CreateSwapchain(GraphicsDevice device)
    {
        _window = WindowTestsBuilder.OpenHidden(WindowWidth, WindowHeight, null, _deviceBuilder.Log);
        if (_window.Handles.System == WindowSystem.None)
        {
            Assert.Skip("SDL opened its window on a driver nothing draws into.");
        }

        SwapchainDescription description = new SwapchainDescription(_window.Handles, WindowWidth, WindowHeight);
        description.Name = "Test swapchain";
        try
        {
            return device.CreateSwapchain(description);
        }
        catch (GraphicsUnavailableException exception)
        {
            Assert.Skip(exception.Message);
            throw;
        }
    }

    public void ResizeWindow(int width, int height)
    {
        _window!.SetMode(WindowMode.Windowed, new WindowSize(width, height));
        _window.PumpEvents();
    }

    /// <summary>Acquires a back buffer, clears it to the color, copies it to the CPU, presents it and returns its pixels.</summary>
    public uint[] RenderFrame(GraphicsDevice device, Swapchain swapchain, Vector4 color)
    {
        GpuTexture backBuffer = swapchain.AcquireNextTexture()!;
        TextureDescription description = backBuffer.Description;
        int pitch = description.Format.GetCopyRowPitch(description.Width);
        BufferDescription readbackDescription = new BufferDescription((long)pitch * description.Height, BufferUsage.CopyDestination, MemoryLocation.Readback);
        using GpuBuffer readback = device.CreateBuffer(readbackDescription);
        using CommandList commands = device.CreateCommandList();

        commands.Begin();
        commands.Barrier(backBuffer, ResourceState.RenderTarget);
        ColorTarget[] targets = new ColorTarget[] { new ColorTarget(backBuffer, LoadAction.Clear, color) };
        commands.BeginRendering(targets);
        commands.EndRendering();
        commands.Barrier(backBuffer, ResourceState.CopySource);
        commands.CopyTextureToBuffer(backBuffer, readback, 0);
        commands.Barrier(backBuffer, ResourceState.Present);
        commands.End();
        device.Submit(commands);
        swapchain.Present();
        device.WaitIdle();

        return GraphicsDeviceTestsBuilder.ReadRows(readback, description);
    }

    /// <summary>A color as Bgra8UNorm bytes read back little-endian.</summary>
    public static uint Bgra(Vector4 color)
    {
        Vector4 scaled = color * 255;
        return GraphicsDeviceTestsBuilder.Rgba((byte)scaled.Z, (byte)scaled.Y, (byte)scaled.X, (byte)scaled.W);
    }

    public void Dispose()
    {
        if (_window != null)
        {
            _window.Dispose();
        }

        _deviceBuilder.Dispose();
    }
}
