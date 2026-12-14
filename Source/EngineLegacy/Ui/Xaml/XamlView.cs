using System.Numerics;

using FlickerVoid.EngineLegacy.Platform.Input;

using MouseButton = Silk.NET.Input.MouseButton;

namespace FlickerVoid.EngineLegacy.Ui.Xaml;

/// <summary>
/// XAML controls under a NoesisGUI view the window's size: it hands them the window's mouse each frame, moves the focus through them
/// with the game's actions (<see cref="Navigation"/>), moves their time on (layout, bindings, animations) and finds whether the pointer
/// is over one. Views laid out for <see cref="LayoutSize"/> are scaled to fit the window. Keys and typed text reach the controls only
/// while a text box has the focus, as the game's actions read them otherwise. <see cref="XamlSurface"/> draws it; tests of views use it
/// alone, without a GPU. Start <see cref="NoesisRuntime"/> first.
/// </summary>
public sealed class XamlView : IDisposable
{
    private static readonly MouseButton[] Buttons = [MouseButton.Left, MouseButton.Right, MouseButton.Middle];

    private Vector2 _pointer = new(float.NaN);
    private Vector2 _layoutSize;
    private float _sizeFactor = 1;
    private double _time;

    public XamlView(Noesis.FrameworkElement content, int width, int height)
    {
        Content = content;
        View = Noesis.GUI.CreateView(content);

        // Active before its first layout, which can hand a control the focus (FocusOnShow); activating after would take it away.
        View.Activate();
        View.SetFlags(Noesis.RenderFlags.PPAA);
        Width = Math.Max(width, 1);
        Height = Math.Max(height, 1);
        View.SetSize(Width, Height);
        View.Update(0);
    }

    public Noesis.FrameworkElement Content { get; }

    public int Width { get; private set; }

    public int Height { get; private set; }

    /// <summary>
    /// The size the views are laid out for, such as 1920 by 1080: the view is scaled by the smaller of the window's width and height
    /// over it, so one layout serves every resolution; zero lays them out in the window's pixels.
    /// </summary>
    public Vector2 LayoutSize
    {
        get => _layoutSize;
        set
        {
            _layoutSize = value;
            UpdateScale();
        }
    }

    /// <summary>The player's interface size, a factor on the scale (1 fits <see cref="LayoutSize"/> to the window).</summary>
    public float SizeFactor
    {
        get => _sizeFactor;
        set
        {
            _sizeFactor = value;
            UpdateScale();
        }
    }

    /// <summary>Pixels per unit of the views' layout.</summary>
    public float Scale { get; private set; } = 1;

    /// <summary>The actions that move the focus through the controls and take the one in focus; none leaves the focus to the pointer.</summary>
    public XamlNavigation? Navigation { get; set; }

    /// <summary>Whether the pointer was over a control that takes hits when the input was last handed over.</summary>
    public bool CapturesPointer { get; private set; }

    /// <summary>Whether a text box had the keyboard focus when the input was last handed over, so keys went to it.</summary>
    public bool CapturesKeyboard { get; private set; }

    internal Noesis.View View { get; }

    /// <summary>
    /// Noesis's counts of its last frame: the update's and the drawing's time, the triangles, draws and batches drawn, and the work
    /// drawn apart from the frame (masks, opacity groups and render target switches).
    /// </summary>
    public Noesis.ViewStats Stats => View.GetStats();

    public void Resize(int width, int height)
    {
        if (width == Width && height == Height)
        {
            return;
        }

        Width = width;
        Height = height;
        View.SetSize(width, height);
        UpdateScale();
    }

    /// <summary>Hands the frame's mouse, the navigation and, to a text box in focus, the keys and typed text to the controls, and moves their time on.</summary>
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

        if (CapturesKeyboard)
        {
            SendKeys(input);
        }
        else
        {
            Navigation?.Send(View, deltaSeconds);
        }

        _time += deltaSeconds;
        View.Update(_time);
        CapturesPointer = IsOverControl(x, y);
        CapturesKeyboard = Content.Keyboard?.FocusedElement is Noesis.TextBox;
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

    private void SendKeys(IInputState input)
    {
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
    }

    private void UpdateScale()
    {
        float fit = 1;
        if (_layoutSize.X > 0 && _layoutSize.Y > 0)
        {
            fit = MathF.Min(Width / _layoutSize.X, Height / _layoutSize.Y);
        }

        float scale = fit * _sizeFactor;
        if (scale <= 0 || scale == Scale)
        {
            return;
        }

        Scale = scale;
        View.SetScale(scale);
    }

    private bool IsOverControl(int x, int y)
    {
        Noesis.Point point = new(x / Scale, y / Scale);
        Noesis.HitTestResult hit = Noesis.VisualTreeHelper.HitTest(Content, point);
        return hit.VisualHit is not null;
    }
}
