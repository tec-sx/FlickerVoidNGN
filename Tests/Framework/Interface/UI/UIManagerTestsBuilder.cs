using System.Text;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Managers.Input;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Entities;
using Straylight.Framework.Interface.UI.Views;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Interface.UI.Tests;

/// <summary>
/// A playing game with an interface and no window, its screen 1280 by 720, its devices fed by the test, run in frames of a fiftieth
/// of a second, its views read from the test assembly. Its map binds Use to the left button and Interact to E. Disposing it fails
/// the test on any warning or error logged (NoesisGUI logs a binding to a missing property and a missing resource), unless the test
/// looks for them.
/// </summary>
public sealed class UIManagerTestsBuilder : IDisposable
{
    public const float FrameSeconds = 0.02f;
    public const string MapPath = "Input/Controls.slinput";

    public const string Map = """
        {
          "actions": [
            { "id": "Input.Use", "bindings": [ { "button": "Left" } ] },
            { "id": "Input.Interact", "bindings": [ { "key": "E" } ] },
            { "id": "Input.Back", "bindings": [ { "key": "Escape" } ] }
          ]
        }
        """;

    private bool _interface = true;
    private bool _problemsExpected;
    private string? _scene;
    private string _map = Map;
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

    public UIManager UI
    {
        get
        {
            return _game!.UI!;
        }
    }

    public UIManagerTestsBuilder WithoutInterface()
    {
        _interface = false;
        return this;
    }

    /// <summary>Another input map in place of <see cref="Map"/>.</summary>
    public UIManagerTestsBuilder WithMap(string json)
    {
        _map = json;
        return this;
    }

    /// <summary>The scene the game starts in.</summary>
    public UIManagerTestsBuilder WithScene(string json)
    {
        Files.Add("Start.slscene", json);
        _scene = "Start.slscene";
        return this;
    }

    /// <summary>Warnings and errors are what the test looks for: they fail nothing.</summary>
    public UIManagerTestsBuilder ExpectingProblems()
    {
        _problemsExpected = true;
        return this;
    }

    public Game Build()
    {
        Files.Add(MapPath, _map);
        GameOptions options = new GameOptions();
        options.Engine.ManualTime = true;
        options.Engine.Workers = 0;
        options.Engine.Input = true;
        options.Engine.Log.Outputs = new ILogOutput[] { Output };
        options.Engine.Resources.Sources = new IFileSource[] { Files };
        options.Interface = _interface;
        options.InputMap = MapPath;
        options.Seed = 5;
        options.StartScene = _scene;
        _game = Game.Create(options);
        if (_game.UI is not null)
        {
            _game.UI.Views.AddSource(typeof(UIManagerTestsBuilder).Assembly, null);
        }

        return _game;
    }

    public Tag Tag(string name)
    {
        return _game!.Tags.Get(name);
    }

    /// <summary>The entity of the started scene by its id.</summary>
    public Entity Find(string id)
    {
        EntityId parsed;
        EntityId.TryParse(id, out parsed);
        return _game!.Names.Find(parsed);
    }

    /// <summary>The XAML as a view over the screen at the order, bound to the view model.</summary>
    public View Show(string xaml, object viewModel, int order)
    {
        View view = UI.Views.Parse(xaml, viewModel);
        UI.Layers.Add(view, order);
        return view;
    }

    /// <summary>The element of the view by its name.</summary>
    public static T Find<T>(View view, string name)
        where T : class
    {
        object found = view.Root.FindName(name);
        T? element = found as T;
        if (element is null)
        {
            throw new InvalidOperationException("The view has no " + typeof(T).Name + " named " + name + ".");
        }

        return element;
    }

    /// <summary>One frame, after the events given since the last.</summary>
    public void Frame()
    {
        Frame(FrameSeconds);
    }

    /// <summary>One frame of the length, after the events given since the last; the game counts at most half a second.</summary>
    public void Frame(float seconds)
    {
        _game!.Engine.Time.Advance(TimeSpan.FromSeconds(seconds));
        _game.RunFrame();
    }

    /// <summary>Turns the wheel by notches at the pointer, for a frame.</summary>
    public void Scroll(float notches)
    {
        _game!.Engine.Input!.Events.Add(InputEvent.Scrolled(notches));
    }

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

    /// <summary>Presses and lets go of the left button at the pixel, a frame each.</summary>
    public void Click(float x, float y)
    {
        Point(x, y);
        Press(MouseButton.Left);
        Frame();
        Release(MouseButton.Left);
        Frame();
    }

    /// <summary>Presses the left button a second time within a double click's time, and lets go, a frame each.</summary>
    public void DoubleClick(float x, float y)
    {
        Point(x, y);
        _game!.Engine.Input!.Events.Add(InputEvent.ButtonDown(MouseButton.Left, 2));
        Frame();
        Release(MouseButton.Left);
        Frame();
    }

    /// <summary>Presses and lets go of the key, both in the next frame.</summary>
    public void Tap(Key key)
    {
        Press(key);
        Release(key);
    }

    public void LoseFocus()
    {
        _game!.Engine.Input!.Events.Add(InputEvent.FocusLost());
    }

    public void Type(string text)
    {
        foreach (Rune character in text.EnumerateRunes())
        {
            _game!.Engine.Input!.Events.Add(InputEvent.TextTyped(character.Value));
        }
    }

    /// <summary>The pointer to a place in pixels from the screen's top left.</summary>
    public void Point(float x, float y)
    {
        _game!.Engine.Input!.Events.Add(InputEvent.MouseMoved(x, y));
    }

    /// <summary>The warnings and errors logged, a line each.</summary>
    public string Warnings()
    {
        _game!.Engine.Log.Flush();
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

    public void Dispose()
    {
        string warnings = string.Empty;
        if (_game is not null)
        {
            warnings = Warnings();
            _game.Dispose();
        }

        for (int i = 0; i < Output.Count; i++)
        {
            LogLevel level = Output.GetLevel(i);
            if (level >= LogLevel.Warning && !_problemsExpected)
            {
                Assert.Fail("Something was logged: " + warnings);
            }
        }
    }
}
