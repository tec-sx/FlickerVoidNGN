using System.Numerics;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Graphics;
using Straylight.Engine.Graphics.Buffers;
using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Textures;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Elements;
using Straylight.Framework.Elements.Models;
using Straylight.Framework.Graphics.Views;

namespace Straylight.Framework.UI.Tests.Drawing;

/// <summary>
/// A game drawing off screen into a 64 by 64 main view with validation on, its interface laid out at that size, so a unit is a pixel;
/// skips the test without Vulkan 1.3. Disposing it fails the test on any warning or error logged.
/// </summary>
public sealed class UIPassTestsBuilder : IDisposable
{
    public const int Size = 64;

    private Game? _game;
    private string? _scene;

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(64, 8192);

    /// <summary>The game's files beside the built content.</summary>
    public MemoryFileSource Files { get; } = new MemoryFileSource("content");

    public Game Game
    {
        get
        {
            return _game!;
        }
    }

    public UIManager UI
    {
        get
        {
            return _game!.UI!;
        }
    }

    /// <summary>The scene the game starts in, seen by its first camera.</summary>
    public UIPassTestsBuilder WithScene(string json)
    {
        Files.Add("Start.slscene", json);
        _scene = "Start.slscene";
        return this;
    }

    public Game Build()
    {
        string content = Path.Combine(AppContext.BaseDirectory, "Content");
        GameOptions options = new GameOptions();
        options.Engine.ManualTime = true;
        options.Engine.Workers = 0;
        options.Engine.Input = true;
        options.Engine.Log.Outputs = new ILogOutput[] { Output };
        options.Engine.Resources.Sources = new IFileSource[] { Files, new FolderSource(content) };
        GraphicsOptions graphics = new GraphicsOptions();
        graphics.Device.PipelineCacheFolder = null;
        graphics.Device.Validation = true;
        graphics.VSync = false;
        options.Engine.Graphics = graphics;
        options.StartScene = _scene;
        options.MainView = new RenderViewDescription(Size, Size, RenderLayers.World);
        try
        {
            _game = Game.Create(options);
        }
        catch (GraphicsUnavailableException exception)
        {
            Assert.Skip(exception.Message);
            throw;
        }
        catch (InvalidOperationException exception)
        {
            Assert.Skip(exception.Message);
            throw;
        }

        _game.Graphics!.MainView.Renderer.RayTracing = false;
        _game.UI!.LayoutSize = new Vector2(Size, Size);
        _game.UI.AddViews(typeof(UIPassTestsBuilder).Assembly);
        return _game;
    }

    public View Show(ViewModel model) => UI.Screen.Show(model, ViewOrders.Hud);

    public void Run(int frames)
    {
        for (int i = 0; i < frames; i++)
        {
            _game!.Engine.Time.Advance(TimeSpan.FromSeconds(1.0 / 60));
            _game.RunFrame();
        }
    }

    /// <summary>The main view's pixels, row by row, 4 bytes each, red in the lowest.</summary>
    public uint[] ReadView()
    {
        return Read(_game!.Graphics!.MainView.Target!);
    }

    public uint[] Read(GpuTexture texture)
    {
        GraphicsDevice device = _game!.Engine.Graphics!.Device;
        TextureDescription description = texture.Description;
        int pitch = description.Format.GetCopyRowPitch(description.Width);
        BufferDescription readbackDescription = new BufferDescription((long)pitch * description.Height, BufferUsage.CopyDestination, MemoryLocation.Readback);
        using GpuBuffer readback = device.CreateBuffer(readbackDescription);
        using CommandList commands = device.CreateCommandList();
        commands.Begin();
        commands.Barrier(texture, ResourceState.CopySource);
        commands.CopyTextureToBuffer(texture, readback, 0, 0);
        commands.Barrier(texture, ResourceState.ShaderRead);
        commands.End();
        device.Submit(commands);
        device.WaitIdle();
        uint[] pixels = new uint[description.Width * description.Height];
        byte[] row = new byte[description.Width * 4];
        for (int y = 0; y < description.Height; y++)
        {
            readback.Read(row, (long)y * pitch);
            Span<uint> destination = pixels.AsSpan(y * description.Width, description.Width);
            MemoryMarshal.Cast<byte, uint>(row).CopyTo(destination);
        }

        return pixels;
    }

    public static byte Red(uint pixel)
    {
        return (byte)(pixel & 0xFF);
    }

    public static byte Green(uint pixel)
    {
        return (byte)((pixel >> 8) & 0xFF);
    }

    public static byte Blue(uint pixel)
    {
        return (byte)((pixel >> 16) & 0xFF);
    }

    public void Dispose()
    {
        if (_game is not null)
        {
            _game.Dispose();
        }

        for (int i = 0; i < Output.Count; i++)
        {
            if (Output.GetLevel(i) >= LogLevel.Warning)
            {
                Assert.Fail("Something was logged: " + new string(Output.GetText(i)));
            }
        }
    }
}
