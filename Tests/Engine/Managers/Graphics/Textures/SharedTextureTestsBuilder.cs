using System;

using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Textures;

namespace Straylight.Engine.Managers.Graphics.Tests.Textures;

/// <summary>Makes a device that can share, skipping the test where the driver can't export memory and semaphores, and a small shared texture on it.</summary>
internal sealed class SharedTextureTestsBuilder : IDisposable
{
    public const int Width = 8;
    public const int Height = 4;

    private readonly GraphicsDeviceTestsBuilder _device = new GraphicsDeviceTestsBuilder();

    public GraphicsDevice BuildDevice()
    {
        GraphicsDevice device = _device.Build();
        if (!device.CanShare)
        {
            device.Dispose();
            Assert.Skip("The Vulkan driver can't export memory and semaphores.");
        }

        return device;
    }

    public static SharedTexture CreateSharedTexture(GraphicsDevice device)
    {
        TextureDescription description = new TextureDescription(Width, Height, PixelFormat.Rgba8UNorm, TextureUsage.RenderTarget | TextureUsage.CopySource);
        return device.CreateSharedTexture(description);
    }

    public void Dispose()
    {
        _device.Dispose();
    }
}
