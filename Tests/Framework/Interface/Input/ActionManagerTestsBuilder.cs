using System.Text;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Managers.Input;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Interface.Input.Tests;

/// <summary>
/// A playing game with an interface, its devices fed by the test, run in frames of a fiftieth of a second; content is files in
/// memory, the map at <see cref="MapPath"/> and the player's bindings at <see cref="BindingsPath"/>. Disposing it fails the test on
/// any error logged.
/// </summary>
public sealed class ActionManagerTestsBuilder : IDisposable
{
    public const float FrameSeconds = 0.02f;
    public const string MapPath = "Input/Controls.slinput";
    public const string BindingsPath = "User/Bindings.slinput";

    public const string Map = """
        {
          "actions": [
            { "id": "Input.Use", "bindings": [ { "button": "Left" }, { "gamepad": "South" } ] },
            { "id": "Input.Move", "bindings": [
              { "key": "W", "value": [0, 1] }, { "key": "A", "value": [-1, 0] }, { "key": "S", "value": [0, -1] }, { "key": "D", "value": [1, 0] },
              { "stick": "Left" } ] },
            { "id": "Input.Look", "bindings": [ { "mouseMovement": true, "value": [0.5, 0.25] }, { "stick": "Right", "value": [2, 2] } ] },
            { "id": "Input.Interact", "bindings": [ { "key": "E" } ] },
            { "id": "Input.Skip", "hold": 0.5, "bindings": [ { "key": "Space" }, { "axis": "RightTrigger" } ] },
            { "id": "Input.Hub", "bindings": [ { "key": "Tab" } ] },
            { "id": "Input.NextPage", "bindings": [ { "key": "E" } ] },
            { "id": "Input.Back", "bindings": [ { "key": "Escape" }, { "gamepad": "East" } ] },
            { "id": "Input.Zoom", "bindings": [ { "scroll": true } ] }
          ],
          "contexts": [
            { "id": "Input.Context.World", "actions": [ "Input.Use", "Input.Move", "Input.Look", "Input.Interact", "Input.Skip", "Input.Hub", "Input.Back", "Input.Zoom" ] },
            { "id": "Input.Context.Hub", "actions": [ "Input.Hub", "Input.NextPage", "Input.Back" ] },
            { "id": "Input.Context.Cutscene", "actions": [ "Input.Skip" ] }
          ],
          "world": "Input.Context.World"
        }
        """;

    private string? _map = Map;
    private string? _scene;
    private bool _interface = true;
    private bool _bindingsFile = true;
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

    public ActionManager Input
    {
        get
        {
            return _game!.Input!;
        }
    }

    public ActionManagerTestsBuilder WithMap(string? json)
    {
        _map = json;
        return this;
    }

    public ActionManagerTestsBuilder WithScene(string json)
    {
        Files.Add("Start.slscene", json);
        _scene = "Start.slscene";
        return this;
    }

    /// <summary>The player's bindings file, there before the game starts.</summary>
    public ActionManagerTestsBuilder WithPlayersBindings(string json)
    {
        Files.Add(BindingsPath, json);
        return this;
    }

    /// <summary>No file for the player's bindings: they last as long as the game.</summary>
    public ActionManagerTestsBuilder WithoutBindingsFile()
    {
        _bindingsFile = false;
        return this;
    }

    public ActionManagerTestsBuilder WithoutInterface()
    {
        _interface = false;
        return this;
    }

    public Game Build()
    {
        if (_map is not null)
        {
            Files.Add(MapPath, _map);
        }

        GameOptions options = new GameOptions();
        options.Engine.ManualTime = true;
        options.Engine.Workers = 0;
        options.Engine.Input = true;
        options.Engine.Log.Outputs = new ILogOutput[] { Output };
        options.Engine.Resources.Sources = new IFileSource[] { Files };
        options.Interface = _interface;
        if (_map is not null)
        {
            options.InputMap = MapPath;
        }

        if (_bindingsFile)
        {
            options.UserBindingsFile = BindingsPath;
        }

        options.Seed = 5;
        options.StartScene = _scene;
        _game = Game.Create(options);
        return _game;
    }

    public Tag Tag(string name)
    {
        return _game!.Tags.Get(name);
    }

    /// <summary>One frame, after the events given since the last.</summary>
    public void Frame()
    {
        Frame(FrameSeconds);
    }

    public void Frame(float seconds)
    {
        _game!.Engine.Time.Advance(TimeSpan.FromSeconds(seconds));
        _game.RunFrame();
    }

    /// <summary>Frames of a fiftieth of a second for the seconds given.</summary>
    public void Run(float seconds)
    {
        int frames = (int)MathF.Ceiling((seconds / FrameSeconds) - 0.001f);
        for (int i = 0; i < frames; i++)
        {
            Frame();
        }
    }

    public void Press(Key key)
    {
        _game!.Engine.Input!.Events.Add(InputEvent.KeyDown(key));
    }

    public void Release(Key key)
    {
        _game!.Engine.Input!.Events.Add(InputEvent.KeyUp(key));
    }

    public void Press(MouseButton button)
    {
        _game!.Engine.Input!.Events.Add(InputEvent.ButtonDown(button));
    }

    public void Release(MouseButton button)
    {
        _game!.Engine.Input!.Events.Add(InputEvent.ButtonUp(button));
    }

    public void Press(GamepadButton button)
    {
        _game!.Engine.Input!.Events.Add(InputEvent.GamepadButtonDown(0, button));
    }

    public void Release(GamepadButton button)
    {
        _game!.Engine.Input!.Events.Add(InputEvent.GamepadButtonUp(0, button));
    }

    public void Move(GamepadAxis axis, float value)
    {
        _game!.Engine.Input!.Events.Add(InputEvent.GamepadAxisMoved(0, axis, value));
    }

    /// <summary>A gamepad plugged in at the number.</summary>
    public void Connect(int gamepad)
    {
        _game!.Engine.Input!.Events.ConnectGamepad(gamepad, "Pad " + gamepad);
    }

    public void Press(GamepadButton button, int gamepad)
    {
        _game!.Engine.Input!.Events.Add(InputEvent.GamepadButtonDown(gamepad, button));
    }

    public void Release(GamepadButton button, int gamepad)
    {
        _game!.Engine.Input!.Events.Add(InputEvent.GamepadButtonUp(gamepad, button));
    }

    /// <summary>The pointer to a place in pixels from the window's top left.</summary>
    public void Point(float x, float y)
    {
        _game!.Engine.Input!.Events.Add(InputEvent.MouseMoved(x, y));
    }

    public void Scroll(float notches)
    {
        _game!.Engine.Input!.Events.Add(InputEvent.Scrolled(notches));
    }

    public void Dispose()
    {
        if (_game is not null)
        {
            _game.Dispose();
        }

        for (int i = 0; i < Output.Count; i++)
        {
            if (Output.GetLevel(i) >= LogLevel.Error)
            {
                string text = new string(Output.GetText(i));
                Assert.Fail("An error was logged: " + text);
            }
        }
    }

    /// <summary>The warnings and errors logged, a line each.</summary>
    public string Warnings()
    {
        StringBuilder text = new StringBuilder();
        for (int i = 0; i < Output.Count; i++)
        {
            if (Output.GetLevel(i) >= LogLevel.Warning)
            {
                text.Append(Output.GetText(i));
                text.Append('\n');
            }
        }

        return text.ToString();
    }
}
