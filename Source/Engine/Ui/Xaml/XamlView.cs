using System.Numerics;

using FlickerVoid.Engine.Platform.Input;

using MouseButton = Silk.NET.Input.MouseButton;

namespace FlickerVoid.Engine.Ui.Xaml;

/// <summary>
/// XAML controls under a NoesisGUI view the window's size: it hands them the window's mouse, keys and typed text each frame, moves
/// their time on (layout, bindings, animations) and finds whether the pointer is over one. <see cref="XamlSurface"/> draws it; tests
/// of views use it alone, without a GPU. Start <see cref="NoesisRuntime"/> first.
/// </summary>
public sealed class XamlView : IDisposable
{
    private static readonly MouseButton[] Buttons = [MouseButton.Left, MouseButton.Right, MouseButton.Middle];

    private Vector2 _pointer = new(float.NaN);
    private double _time;

    public XamlView(Noesis.FrameworkElement content, int width, int height)
    {
        Content = content;
        View = Noesis.GUI.CreateView(content);
        View.SetFlags(Noesis.RenderFlags.PPAA);
        Width = Math.Max(width, 1);
        Height = Math.Max(height, 1);
        View.SetSize(Width, Height);
        View.Activate();
        View.Update(0);
    }

    public Noesis.FrameworkElement Content { get; }

    public int Width { get; private set; }

    public int Height { get; private set; }

    /// <summary>Whether the pointer was over a control that takes hits when the input was last handed over.</summary>
    public bool CapturesPointer { get; private set; }

    internal Noesis.View View { get; }

    public void Resize(int width, int height)
    {
        if (width == Width && height == Height)
        {
            return;
        }

        Width = width;
        Height = height;
        View.SetSize(width, height);
    }

    /// <summary>Hands the frame's mouse, keys and typed text to the controls and moves their time on.</summary>
    public void Update(IInputState input, float deltaSeconds)
    {
        int x = (int)input.MousePosition.X;
        int y = (int)input.MousePosition.Y;
        if (input.MousePosition != _pointer)
        {
            _pointer = input.MousePosition;
            View.MouseMove(x, y);
        }

        foreach (MouseButton button in Buttons)
        {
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

        if (input.ScrollDelta != 0)
        {
            View.MouseWheel(x, y, (int)(input.ScrollDelta * 120));
        }

        foreach ((Silk.NET.Input.Key key, Noesis.Key noesisKey) in XamlKeys.Map)
        {
            if (input.WasPressed(key))
            {
                View.KeyDown(noesisKey);
            }

            if (input.WasReleased(key))
            {
                View.KeyUp(noesisKey);
            }
        }

        foreach (char character in input.TypedText)
        {
            View.Char(character);
        }

        _time += deltaSeconds;
        View.Update(_time);
        CapturesPointer = IsOverControl(x, y);
    }

    public void Dispose() => View.Deactivate();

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

    private bool IsOverControl(int x, int y)
    {
        Noesis.Point point = new(x, y);
        Noesis.HitTestResult hit = Noesis.VisualTreeHelper.HitTest(Content, point);
        return hit.VisualHit is not null;
    }
}
