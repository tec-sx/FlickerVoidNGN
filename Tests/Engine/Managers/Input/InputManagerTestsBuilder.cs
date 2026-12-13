using Straylight.Engine.Managers.Input;
using Straylight.Engine.Services.Logging;

namespace Straylight.Engine.Managers.Input.Tests;

/// <summary>Builds the input manager under test, with keys and buttons already held when a test asks, and the frame begun.</summary>
internal sealed class InputManagerTestsBuilder
{
    private readonly List<InputEvent> _before = new List<InputEvent>();

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(16, 4096);

    public InputManagerTestsBuilder WithKeyHeld(Key key)
    {
        _before.Add(InputEvent.KeyDown(key));
        return this;
    }

    public InputManagerTestsBuilder WithButtonHeld(MouseButton button)
    {
        _before.Add(InputEvent.ButtonDown(button));
        return this;
    }

    public InputManagerTestsBuilder WithMouseAt(float x, float y)
    {
        _before.Add(InputEvent.MouseMoved(x, y));
        return this;
    }

    public InputManager Build()
    {
        LogOptions logOptions = new LogOptions();
        logOptions.Outputs = new ILogOutput[] { Output };
        Log log = new Log(logOptions);
        InputManager input = new InputManager(log.Category("Input"));
        foreach (InputEvent item in _before)
        {
            input.Events.Add(item);
        }

        input.BeginFrame();
        input.EndFrame();
        return input;
    }
}
