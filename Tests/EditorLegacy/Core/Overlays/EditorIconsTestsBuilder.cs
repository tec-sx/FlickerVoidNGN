using System.Numerics;

using Arch.Core;

using FlickerVoid.EditorLegacy.Core.Cameras;
using FlickerVoid.EngineLegacy.Cameras.Triggers;
using FlickerVoid.EngineLegacy.Rendering;
using FlickerVoid.EngineLegacy.Rendering.Cameras;
using FlickerVoid.EngineLegacy.Rendering.GlobalIllumination;
using FlickerVoid.EngineLegacy.Rendering.Lighting;
using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Loop;

using Microsoft.Extensions.Logging.Abstractions;

namespace FlickerVoid.EditorLegacy.Core.Tests.Overlays;

/// <summary>Builds a world with rendering components, seen by an editor camera looking at the origin from 10 units in a 640x480 viewport.</summary>
internal sealed class EditorIconsTestsBuilder : IDisposable
{
    public const int Width = 640;
    public const int Height = 480;

    private readonly Game _game;

    public EditorIconsTestsBuilder()
    {
        _game = new Game(NullLoggerFactory.Instance);
        _game.AddRendering();
        Camera.LookAt(Vector3.Zero, 0.3f, -0.4f, 10);
    }

    public World World => _game.World;

    public EditorCamera Camera { get; } = new();

    public Entity AddPointLight(Vector3 position, Vector3 color)
    {
        Transform transform = new() { Position = position };
        PointLight light = new() { Color = color };
        return _game.World.Create(transform, light);
    }

    public Entity AddSpotLight(Vector3 position)
    {
        Transform transform = new() { Position = position };
        return _game.World.Create(transform, new SpotLight());
    }

    public Entity AddCamera(Vector3 position)
    {
        Transform transform = new() { Position = position };
        return _game.World.Create(transform, new Camera());
    }

    /// <summary>A trigger area whose box is centred one unit above its entity, with a camera cue.</summary>
    public Entity AddCameraCue(Vector3 position)
    {
        Transform transform = new() { Position = position };
        TriggerArea area = new() { Offset = Vector3.UnitY };
        return _game.World.Create(transform, area, new CameraCue());
    }

    public Entity AddIrradianceVolume(Vector3 position)
    {
        Transform transform = new() { Position = position };
        return _game.World.Create(transform, new IrradianceVolume());
    }

    public void Dispose()
    {
        _game.Dispose();
    }
}
