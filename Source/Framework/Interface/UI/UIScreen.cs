using System;
using System.Numerics;
using Straylight.Engine.Managers.Input;

namespace Straylight.Framework.Interface.UI;

/// <summary>
/// The interface's one NoesisGUI view over the screen, the layers in its root, laid out for the layout size scaled to fit the
/// screen: it hands its controls what the mouse did, and the keys and typed text while a text box has the focus, in the order it
/// happened, moves their time on and finds whether the pointer is over one that takes hits.
/// </summary>
internal sealed class UIScreen : IDisposable
{
    public readonly Noesis.Grid Root;
    public readonly Noesis.View View;

    private static readonly Vector2 Outside = new Vector2(-1, -1);

    private Vector2 _pointer = Outside;
    private double _time;
    private int _width;
    private int _height;
    private float _scale = 1;
    private float _wheel;
    private int _layers = -1;

    public UIScreen(int width, int height)
    {
        Root = new Noesis.Grid();
        View = Noesis.GUI.CreateView(Root);

        // Active before its first layout, which can hand a control the focus; activating after would take it away.
        View.Activate();
        View.SetFlags(Noesis.RenderFlags.PPAA);
        _width = Math.Max(width, 1);
        _height = Math.Max(height, 1);
        View.SetSize(_width, _height);
        View.Update(0);
    }

    public int Width
    {
        get
        {
            return _width;
        }
    }

    public int Height
    {
        get
        {
            return _height;
        }
    }

    /// <summary>Whether any layer that is not hidden lies over the screen.</summary>
    public bool HasVisibleLayers
    {
        get
        {
            Noesis.UIElementCollection layers = Root.Children;
            int count = layers.Count;
            for (int i = 0; i < count; i++)
            {
                if (layers[i].Visibility == Noesis.Visibility.Visible)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Pixels a unit of the layout.</summary>
    public float Scale
    {
        get
        {
            return _scale;
        }
    }

    /// <summary>Whether the pointer was over a control that takes hits when the mouse was last handed over.</summary>
    public bool IsPointerOver { get; private set; }

    /// <summary>Whether a text box had the keyboard focus when the devices were last read, so the keys went to it.</summary>
    public bool CapturesKeyboard { get; private set; }

    public void Resize(int width, int height)
    {
        width = Math.Max(width, 1);
        height = Math.Max(height, 1);
        if (width == _width && height == _height)
        {
            return;
        }

        _width = width;
        _height = height;
        View.SetSize(width, height);
    }

    public void SetScale(float scale)
    {
        if (scale <= 0 || scale == _scale)
        {
            return;
        }

        _scale = scale;
        View.SetScale(scale);
    }

    /// <summary>Plays the frame's events to the controls, the keys and the typed text only to a text box in focus.</summary>
    public void ReadDevices(InputManager input)
    {
        bool typing = HasTextFocus();
        Vector2 pointer = _pointer;
        ReadOnlySpan<InputEvent> events = input.FrameEvents;
        for (int i = 0; i < events.Length; i++)
        {
            ref readonly InputEvent item = ref events[i];
            switch (item.Type)
            {
                case InputEventType.MouseMoved:
                    pointer = new Vector2(item.X, item.Y);
                    break;
                case InputEventType.ButtonDown:
                    MovePointer(pointer);
                    PressButton((MouseButton)item.Code, item.X == 2);
                    typing |= HasTextFocus();
                    break;
                case InputEventType.ButtonUp:
                    MovePointer(pointer);
                    View.MouseButtonUp((int)pointer.X, (int)pointer.Y, ToNoesis((MouseButton)item.Code));
                    break;
                case InputEventType.Scrolled:
                    MovePointer(pointer);
                    Scroll(item.X);
                    break;
                case InputEventType.KeyDown:
                case InputEventType.KeyUp:
                    if (typing)
                    {
                        SendKey((Key)item.Code, item.Type == InputEventType.KeyDown);
                    }

                    break;
                case InputEventType.TextTyped:
                    if (typing)
                    {
                        View.Char((uint)item.Code);
                    }

                    break;
                case InputEventType.FocusLost:
                    LetGo(input, typing);
                    break;
            }
        }

        MovePointer(input.MousePosition);
        IsPointerOver = IsOverControl((int)_pointer.X, (int)_pointer.Y);

        // The keys of a frame go to one: a text box that gave its focus back on one of them had them all.
        CapturesKeyboard = typing || HasTextFocus();
    }

    /// <summary>Moves the controls' time on: bindings, layout, animations; a screen that had no layers and has none does nothing.</summary>
    public void Update(float seconds)
    {
        _time += seconds;
        int layers = Root.Children.Count;
        if (layers == 0 && _layers == 0)
        {
            return;
        }

        _layers = layers;
        View.Update(_time);
        CapturesKeyboard = HasTextFocus();
    }

    /// <summary>Whether a control that takes hits is at the pixel.</summary>
    public bool IsOverControl(int x, int y)
    {
        Noesis.Point point = new Noesis.Point(x / _scale, y / _scale);
        Noesis.HitTestResult hit = Noesis.VisualTreeHelper.HitTest(Root, point);
        return hit.VisualHit is not null;
    }

    public void Dispose()
    {
        View.Deactivate();
    }

    private static Noesis.MouseButton ToNoesis(MouseButton button)
    {
        switch (button)
        {
            case MouseButton.Right:
                return Noesis.MouseButton.Right;
            case MouseButton.Middle:
                return Noesis.MouseButton.Middle;
            case MouseButton.Back:
                return Noesis.MouseButton.XButton1;
            case MouseButton.Forward:
                return Noesis.MouseButton.XButton2;
            default:
                return Noesis.MouseButton.Left;
        }
    }

    private bool HasTextFocus()
    {
        Noesis.Keyboard? keyboard = Root.Keyboard;
        if (keyboard is null)
        {
            return false;
        }

        return keyboard.FocusedElement is Noesis.TextBox;
    }

    // The mouse is told only where it was when something happened there, and where the frame left it: a fast mouse moves many times a frame.
    private void MovePointer(Vector2 pointer)
    {
        if (pointer != _pointer)
        {
            _pointer = pointer;
            View.MouseMove((int)pointer.X, (int)pointer.Y);
        }
    }

    private void PressButton(MouseButton button, bool again)
    {
        int x = (int)_pointer.X;
        int y = (int)_pointer.Y;
        Noesis.MouseButton noesisButton = ToNoesis(button);
        if (again)
        {
            View.MouseDoubleClick(x, y, noesisButton);
        }
        else
        {
            View.MouseButtonDown(x, y, noesisButton);
        }
    }

    // Whole parts of a notch (120) go to the views; what is less waits for the next turn, as a touchpad scrolls by little.
    private void Scroll(float notches)
    {
        _wheel += notches * 120;
        int turned = (int)_wheel;
        _wheel -= turned;
        if (turned != 0)
        {
            View.MouseWheel((int)_pointer.X, (int)_pointer.Y, turned);
        }
    }

    private void SendKey(Key key, bool down)
    {
        Noesis.Key noesisKey = UIKeys.Find(key);
        if (noesisKey == Noesis.Key.None)
        {
            return;
        }

        if (down)
        {
            View.KeyDown(noesisKey);
        }
        else
        {
            View.KeyUp(noesisKey);
        }
    }

    // The window lost the keyboard: what was held is let go away from every control, so no button is pressed by it.
    private void LetGo(InputManager input, bool typing)
    {
        MovePointer(Outside);
        for (int code = (int)MouseButton.Left; code <= (int)MouseButton.Forward; code++)
        {
            MouseButton button = (MouseButton)code;
            if (input.WasReleased(button))
            {
                View.MouseButtonUp((int)Outside.X, (int)Outside.Y, ToNoesis(button));
            }
        }

        if (!typing)
        {
            return;
        }

        ReadOnlySpan<UIKeys.Pair> keys = UIKeys.Pairs;
        for (int i = 0; i < keys.Length; i++)
        {
            if (input.WasReleased(keys[i].Key))
            {
                View.KeyUp(keys[i].NoesisKey);
            }
        }
    }
}
