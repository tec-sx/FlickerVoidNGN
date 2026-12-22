using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Managers.Graphics;
using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Cameras;
using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Meshes;
using Straylight.Engine.Managers.Graphics.Rendering;
using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Entities;
using Straylight.Framework.Presentation.Graphics.Views;

namespace Straylight.Framework.Presentation.Graphics.Tests;

/// <summary>
/// A game drawing off screen into a 64 by 64 main view, on whatever GPU there is (lavapipe in the cloud and on CI), with validation
/// on and no rays traced; the main view's camera looks straight down from 10 m, orthographic and 4 m across. Builds skip the test
/// where there is no Vulkan 1.3 GPU. Disposing it fails the test on any error logged. Meshes it makes are boxes, made in code or
/// written as model files in memory (the arm: two joints, a box on each).
/// </summary>
public sealed class RenderManagerTestsBuilder : IDisposable
{
    public const int Size = 64;

    public const string Tags = """
        { "tags": [ "Outline.Focus", "Outline.Hover", "Pause.Test" ] }
        """;

    public const string ArmModel = "Models/Arm.glb";
    public const string ArmSkeleton = "Models/Arm.slskeleton";

    private readonly List<string> _scenes = new List<string>();
    private bool _graphics = true;
    private bool _screenMainView;
    private Game? _game;

    public MemoryFileSource Files { get; } = new MemoryFileSource("content");

    public MemoryFileSource SavesFolder { get; } = new MemoryFileSource("saves");

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(64, 8192);

    public Game Game
    {
        get
        {
            return _game!;
        }
    }

    public RenderManager Graphics
    {
        get
        {
            return _game!.Graphics!;
        }
    }

    public RenderManagerTestsBuilder WithScene(string path, string json)
    {
        Files.Add(path, json);
        _scenes.Add(path);
        return this;
    }

    /// <summary>A main view whose texture keeps its picture as a screen shows it (sRGB), as an editor's viewport does.</summary>
    public RenderManagerTestsBuilder WithScreenMainView()
    {
        _screenMainView = true;
        return this;
    }

    /// <summary>A game whose Engine has no Graphics Manager, as a server's or a test's.</summary>
    public RenderManagerTestsBuilder WithoutGraphics()
    {
        _graphics = false;
        return this;
    }

    public int CountWarnings()
    {
        int count = 0;
        for (int i = 0; i < Output.Count; i++)
        {
            if (Output.GetLevel(i) == LogLevel.Warning)
            {
                count++;
            }
        }

        return count;
    }

    public Game Build()
    {
        Files.Add("Tags.sltags", Tags);
        ArmFiles.Add(Files);
        string content = Path.Combine(AppContext.BaseDirectory, "Content");
        GameOptions options = new GameOptions();
        options.Engine.ManualTime = true;
        options.Engine.Workers = 0;
        options.Engine.Log.Outputs = new ILogOutput[] { Output };
        options.Engine.Resources.Sources = new IFileSource[] { Files, new FolderSource(content) };
        if (_graphics)
        {
            GraphicsOptions graphics = new GraphicsOptions();
            graphics.Device.PipelineCacheFolder = null;
            graphics.Device.Validation = true;
            graphics.VSync = false;
            options.Engine.Graphics = graphics;
        }

        options.MainView = new RenderViewDescription(Size, Size, RenderLayers.World);
        options.MainView.Srgb = _screenMainView;
        options.TagsFile = "Tags.sltags";
        options.Saves = SavesFolder;
        options.Seed = 3;
        if (_scenes.Count > 0)
        {
            options.StartScene = _scenes[0];
        }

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

        if (_game.Graphics is not null)
        {
            _game.Graphics.MainView.Renderer.RayTracing = false;
            _game.Graphics.MainView.Camera = LookingDown();
        }

        return _game;
    }

    /// <summary>Straight down from 10 m over the middle of the world, orthographic and 4 m across.</summary>
    public static CameraSetup LookingDown()
    {
        CameraProjection lens = CameraProjection.Orthographic(4, 0.1f, 50);
        Quaternion down = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathF.PI / 2);
        return CameraSetup.FromPose(lens, new Vector3(0, 10, 0), down);
    }

    public Entity AddEntity(Vector3 position)
    {
        Entity entity = _game!.Entities.Create();
        Transform place = Transform.Identity;
        place.Position = position;
        _game.Transforms.Add(entity, in place, Entity.None);
        return entity;
    }

    /// <summary>A code-made box of the size, its bottom on its place, with as many parts as asked, each a face pair.</summary>
    public Mesh MakeBox(string name, Vector3 size, int parts)
    {
        MeshData data = Boxes.MakeData(size, parts);
        return _game!.Engine.Graphics!.Meshes.Add(name, in data);
    }

    public Mesh LoadArm()
    {
        string path = MeshTable.GetBuiltPath(ArmModel);
        return _game!.Engine.Resources.Load<Mesh>(path);
    }

    public void Run(int frames)
    {
        for (int i = 0; i < frames; i++)
        {
            _game!.Engine.Time.Advance(TimeSpan.FromSeconds(1.0 / 60));
            _game.RunFrame();
        }
    }

    /// <summary>The pixels of an off-screen view, row by row, 4 bytes each.</summary>
    public uint[] ReadPixels(GpuTexture texture)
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

    public void Dispose()
    {
        if (_game is null)
        {
            return;
        }

        _game.Dispose();
        List<string> errors = new List<string>();
        for (int i = 0; i < Output.Count; i++)
        {
            if (Output.GetLevel(i) >= LogLevel.Error)
            {
                errors.Add(new string(Output.GetText(i)));
            }
        }

        errors.Should().BeEmpty("nothing logged an error");
    }
}
