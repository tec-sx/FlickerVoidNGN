using System.Numerics;
using Hexa.NET.ImGui;
using Straylight.Engine.Managers.Input;
using Straylight.Engine.Services.Logging;

namespace Straylight.Extensions.Interface.Debug.Tests;

public sealed class DebugInterfaceTests : IDisposable
{
    private readonly Log _log = new Log(new LogOptions());
    private readonly DebugInterface _page = new DebugInterface();
    private readonly InputManager _input;
    private readonly FieldWindow _window = new FieldWindow();

    public DebugInterfaceTests()
    {
        _input = new InputManager(_log.Category("Input"));
        _page.Add(_window);
        _page.Visible = true;
        Run(2);
    }

    public void Dispose()
    {
        _page.Dispose();
        _log.Dispose();
    }

    [Fact]
    public void AFieldGetsTheKeysAndTheTextInTheOrderTheyWereTyped()
    {
        _input.Events.Add(InputEvent.TextTyped('x'));
        _input.Events.Add(InputEvent.TextTyped('y'));
        _input.Events.Add(InputEvent.KeyDown(Key.Backspace));
        _input.Events.Add(InputEvent.KeyUp(Key.Backspace));
        _input.Events.Add(InputEvent.TextTyped('a'));
        _input.Events.Add(InputEvent.TextTyped(0x142));
        Run(6);

        _page.WantsKeyboard.Should().BeTrue();
        _window.Text.Should().Be("xał");
    }

    [Fact]
    public void LosingTheWindowsFocusLetsGoOfTheMouse()
    {
        _input.Events.Add(InputEvent.MouseMoved(600, 500));
        _input.Events.Add(InputEvent.ButtonDown(MouseButton.Left));
        Run(2);
        bool held = _window.IsMouseDown;

        _input.Events.Add(InputEvent.FocusLost());
        Run(2);

        held.Should().BeTrue();
        _window.IsMouseDown.Should().BeFalse();
    }

    private void Run(int frames)
    {
        for (int frame = 0; frame < frames; frame++)
        {
            _input.BeginFrame();
            _page.Update(0.02f, 640, 540, _input);
            _input.EndFrame();
        }
    }

    /// <summary>A window of one text field, in focus from its first frame.</summary>
    private sealed class FieldWindow : DebugWindow
    {
        public string Text = "";
        public bool IsMouseDown;

        private bool _focused;

        public FieldWindow()
            : base("Tests", "Field")
        {
            IsOpen = true;
        }

        public override void Draw()
        {
            if (!_focused)
            {
                ImGui.SetKeyboardFocusHere();
                _focused = true;
            }

            ImGui.InputText("Text", ref Text, 64);
            IsMouseDown = ImGui.IsMouseDown(ImGuiMouseButton.Left);
        }
    }
}
