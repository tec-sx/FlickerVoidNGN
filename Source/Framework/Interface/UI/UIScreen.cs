using System;
using System.Numerics;
using Straylight.Engine.Managers.Input;

namespace Straylight.Framework.Interface.UI;

/// <summary>
/// The interface's one NoesisGUI view over the screen, the layers in its root, laid out for the layout size scaled to fit the
/// screen: it hands its controls the mouse, and the keys and typed text while a text box has the focus, moves their time on and
/// finds whether the pointer is over one that takes hits.
/// </summary>
internal sealed class UIScreen : IDisposable
{
    private static readonly MouseButton[] Buttons = new MouseButton[] { MouseButton.Left, MouseButton.Right, MouseButton.Middle };

    public readonly Noesis.Grid Root;
    public readonly Noesis.View View;

    private Vector2 _pointer = new Vector2(float.NaN, float.NaN);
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

    /// <summary>Hands the frame's mouse to the controls, and to a text box in focus the keys and the typed text.</summary>
    public void ReadDevices(InputManager input)
    {
        bool typing = HasTextFocus();
        Vector2 position = input.MousePosition;
        int x = (int)position.X;
        int y = (int)position.Y;
        if (position != _pointer)
        {
            _pointer = position;
            View.MouseMove(x, y);
        }

        for (int i = 0; i < Buttons.Length; i++)
        {
            MouseButton button = Buttons[i];
            Noesis.MouseButton noesisButton = ToNoesis(button);
            if (input.WasPressed(button))
            {
                View.MouseButtonDown(x, y, noesisButton);
            }

            if (input.WasReleased(button))
            {
                View.MouseButtonUp(x, y, noesisButton);
            }
        }

        float scroll = input.ScrollDelta;
        if (scroll != 0)
        {
            // Whole parts of a notch (120) go to the views; what is less waits for the next frames, as a touchpad scrolls by little.
            _wheel += scroll * 120;
            int turned = (int)_wheel;
            _wheel -= turned;
            if (turned != 0)
            {
                View.MouseWheel(x, y, turned);
            }
        }

        if (typing)
        {
            SendKeys(input);
        }

        IsPointerOver = IsOverControl(x, y);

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

    private void SendKeys(InputManager input)
    {
        ReadOnlySpan<UIKeys.Pair> keys = UIKeys.Pairs;
        for (int i = 0; i < keys.Length; i++)
        {
            UIKeys.Pair pair = keys[i];
            if (input.WasPressed(pair.Key))
            {
                View.KeyDown(pair.NoesisKey);
            }

            if (input.WasReleased(pair.Key))
            {
                View.KeyUp(pair.NoesisKey);
            }
        }

        ReadOnlySpan<char> typed = input.TypedText;
        for (int i = 0; i < typed.Length; i++)
        {
            View.Char(typed[i]);
        }
    }
}
