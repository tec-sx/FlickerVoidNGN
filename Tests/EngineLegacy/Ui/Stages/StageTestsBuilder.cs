using System.Numerics;

using Arch.Core;

using FlickerVoid.EngineLegacy.Graphics.Commands;
using FlickerVoid.EngineLegacy.Graphics.Devices;
using FlickerVoid.EngineLegacy.Graphics.Vulkan.Devices;
using FlickerVoid.EngineLegacy.Rendering;
using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Content;
using FlickerVoid.EngineLegacy.Runtime.Loop;
using FlickerVoid.EngineLegacy.Ui.Stages;
using FlickerVoid.EngineLegacy.Ui.Xaml;

using Microsoft.Extensions.Logging;

namespace FlickerVoid.EngineLegacy.Ui.Tests.Stages;

/// <summary>
/// Builds a stage over a game with rendering and stages on a Vulkan device with validation on, skipping the test without Vulkan
/// 1.3: a scene of a camera and an entity on a turntable spinning 80 degrees a second, dragged half a degree a pixel.
/// </summary>
internal sealed class StageTestsBuilder : IDisposable
{
    private readonly string _folder;
    private readonly RecordingLoggerProvider _logs = new();
    private readonly ILoggerFactory _loggerFactory;
    private IGraphicsDevice? _device;
    private StageSystem? _stages;

    public StageTestsBuilder()
    {
        _loggerFactory = LoggerFactory.Create(logging => logging.AddProvider(_logs));
        string folderName = Guid.NewGuid().ToString("N");
        _folder = Path.Combine(Path.GetTempPath(), folderName);
        Directory.CreateDirectory(_folder);
        string scene = """
            { "entities": [
                { "name": "Camera", "components": { "transform": { "position": [0, 1, 3] }, "camera": {} } },
                { "name": "Model", "components": { "transform": {}, "turntable": { "speed": 80, "dragSpeed": 0.5 } } } ] }
            """;
        File.WriteAllText(Path.Combine(_folder, "Stage.fvscene"), scene);
        Game = new Game(_loggerFactory);
    }

    public Game Game { get; }

    public IReadOnlyList<string> Errors => _logs.Errors;

    public Stage Build()
    {
        IGraphicsDevice device = BuildDevice();
        NoesisRuntime.Start(_loggerFactory.CreateLogger("Noesis"));
        Game.AddRendering();
        ContentManager content = new(_folder);
        Game.AddTurntables();
        _stages = Game.AddStages(device, content);
        return _stages.Create("Stage.fvscene");
    }

    /// <summary>A view of the stage, 80 by 60, placed 10 pixels from the left and 5 from the top of <see cref="Room"/>.</summary>
    public static StageView View(Stage stage) => new()
    {
        Stage = stage,
        Width = 80,
        Height = 60,
        Margin = new Noesis.Thickness(10, 5, 0, 0),
        HorizontalAlignment = Noesis.HorizontalAlignment.Left,
        VerticalAlignment = Noesis.VerticalAlignment.Top,
    };

    /// <summary>The interface's root, holding the view.</summary>
    public static Noesis.Grid Room(StageView view)
    {
        Noesis.Grid room = new();
        room.Children.Add(view);
        return room;
    }

    /// <summary>Draws a surface of the view and waits for it; returns whether it drew its controls again.</summary>
    public bool Draw(XamlSurface surface)
    {
        IGraphicsDevice device = _device!;
        using ICommandList commands = device.CreateCommandList();
        commands.Begin();
        surface.Draw(commands);
        commands.End();
        device.Submit(commands);
        device.WaitIdle();
        return surface.Redrew;
    }

    public IGraphicsDevice Device => _device!;

    /// <summary>Records one frame of the stage's drawing, runs it and waits for it; returns whether the stage drew.</summary>
    public bool Draw(Stage stage)
    {
        IGraphicsDevice device = _device!;
        using ICommandList commands = device.CreateCommandList();
        commands.Begin();
        bool drawn = stage.Draw(commands);
        commands.End();
        device.Submit(commands);
        device.WaitIdle();
        return drawn;
    }

    /// <summary>Degrees the model's front (+Z) turned toward +X.</summary>
    public float Yaw(Stage stage)
    {
        Entity model = Entity.Null;
        stage.World.Query(new QueryDescription().WithAll<Turntable>(), (Entity entity) => model = entity);
        Transform transform = stage.World.Get<Transform>(model);
        Vector3 front = Vector3.Transform(Vector3.UnitZ, transform.Rotation);
        float radians = MathF.Atan2(front.X, front.Z);
        return float.RadiansToDegrees(radians);
    }

    public void Dispose()
    {
        _stages?.Dispose();
        Game.Dispose();
        _device?.Dispose();
        _loggerFactory.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    private IGraphicsDevice BuildDevice()
    {
        GraphicsDeviceOptions options = new() { Validation = true };
        try
        {
            _device = new VulkanGraphicsDevice(options, _loggerFactory);
        }
        catch (GraphicsUnavailableException exception)
        {
            Assert.Skip(exception.Message);
            throw;
        }

        return _device;
    }
}
