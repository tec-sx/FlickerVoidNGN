using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Managers.Graphics;
using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Cameras;
using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Mathematics;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Physics;
using Straylight.Framework.Gameplay.Physics.Layers;
using Straylight.Framework.Presentation.Graphics.Views;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Presentation.Solids.Tests;

/// <summary>
/// A game of solids in memory: headless by default, or drawing off screen into a 64 by 64 main view on whatever GPU there is
/// (lavapipe in the cloud), looking straight down from 10 m, orthographic and 4 m across; a drawing test is skipped where there is
/// no Vulkan 1.3 GPU. Disposing it fails the test on any error logged.
/// </summary>
public sealed class SolidTableTestsBuilder : IDisposable
{
    public const int Size = 64;

    public const string ScenePath = "Scenes/Room.slscene";

    private string _scene = string.Empty;
    private bool _graphics;
    private Game? _game;

    public MemoryFileSource Files { get; } = new MemoryFileSource("content");

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(64, 8192);

    public Game Game
    {
        get
        {
            return _game!;
        }
    }

    public SolidTable Solids
    {
        get
        {
            return _game!.Solids;
        }
    }

    /// <summary>A scene of the entities given, one JSON object each, loaded at the start.</summary>
    public SolidTableTestsBuilder WithScene(params string[] entities)
    {
        StringBuilder text = new StringBuilder();
        text.Append("{ \"entities\": [ ");
        for (int i = 0; i < entities.Length; i++)
        {
            if (i > 0)
            {
                text.Append(", ");
            }

            text.Append(entities[i]);
        }

        text.Append(" ] }");
        _scene = text.ToString();
        return this;
    }

    public SolidTableTestsBuilder WithFile(string path, string json)
    {
        Files.Add(path, json);
        return this;
    }

    public SolidTableTestsBuilder WithGraphics()
    {
        _graphics = true;
        return this;
    }

    public Game Build()
    {
        Files.Add("Tags.sltags", "{ \"tags\": [ ] }");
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
        options.TagsFile = "Tags.sltags";
        options.Saves = new MemoryFileSource("saves");
        options.Seed = 3;
        if (_scene.Length > 0)
        {
            Files.Add(ScenePath, _scene);
            options.StartScene = ScenePath;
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
        catch (InvalidOperationException exception) when (_graphics)
        {
            Assert.Skip(exception.Message);
            throw;
        }

        if (_game.Graphics is not null)
        {
            _game.Graphics.MainView.Renderer.RayTracing = false;
            CameraProjection lens = CameraProjection.Orthographic(4, 0.1f, 50);
            Quaternion down = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathF.PI / 2);
            _game.Graphics.MainView.Camera = CameraSetup.FromPose(lens, new Vector3(0, 10, 0), down);
        }

        return _game;
    }

    /// <summary>The scene's entity of the id.</summary>
    public Entity Find(ulong id)
    {
        EntityId name = new EntityId(id);
        return _game!.Names.Find(name);
    }

    public Entity AddEntity(Vector3 position)
    {
        Entity entity = _game!.Entities.Create();
        Transform place = Transform.Identity;
        place.Position = position;
        _game.Transforms.Add(entity, in place, Entity.None);
        return entity;
    }

    /// <summary>What is hit by a ray straight down from 10 m over the point; false for nothing.</summary>
    public bool CastDown(float x, float z, out RayHit hit)
    {
        Vector3 from = new Vector3(x, 10, z);
        Ray ray = new Ray(from, -Vector3.UnitY);
        return _game!.Physics.Raycast(in ray, 20, LayerMask.All, out hit);
    }

    /// <summary>The row the kind writes for the entity, as the editor and templates get it.</summary>
    public string WriteRow(string kind, Entity entity)
    {
        ComponentKind found = _game!.Components.Find(kind)!;
        MemoryStream stream = new MemoryStream();
        System.Text.Json.Utf8JsonWriter writer = new System.Text.Json.Utf8JsonWriter(stream);
        found.Write(entity, writer);
        writer.Flush();
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    public void Run(int frames)
    {
        for (int i = 0; i < frames; i++)
        {
            _game!.Engine.Time.Advance(TimeSpan.FromSeconds(1.0 / 60));
            _game.RunFrame();
        }
    }

    /// <summary>The pixels of the main view, row by row, 4 bytes each.</summary>
    public uint[] ReadPixels()
    {
        GpuTexture texture = _game!.Graphics!.MainView.Target!;
        GraphicsDevice device = _game.Engine.Graphics!.Device;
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

    /// <summary>Every warning logged, one to a line.</summary>
    public string Warnings()
    {
        StringBuilder text = new StringBuilder();
        for (int i = 0; i < Output.Count; i++)
        {
            if (Output.GetLevel(i) == LogLevel.Warning)
            {
                text.Append(Output.GetText(i));
                text.Append('\n');
            }
        }

        return text.ToString();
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
