using System.Numerics;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;

using FlickerVoid.Engine.Platform.Input;

using MouseButton = Silk.NET.Input.MouseButton;

namespace FlickerVoid.Engine.Ui.Surfaces;

/// <summary>
/// The game's interface as Avalonia controls in a window of their own that is never shown on screen: the game's mouse and keys are
/// handed to it each frame, and it is drawn into memory, transparent where it has no controls, for the frame to draw over the scene.
/// It draws straight into a bitmap it keeps (Avalonia's headless frame capture renders far slower and makes a new bitmap each time)
/// and tells where the drawing changed, so only that part of it is uploaded again, and nothing when it did not change.
/// </summary>
public sealed unsafe class UiSurface : IPointerCapture, IDisposable
{
    private static readonly MouseButton[] Buttons = [MouseButton.Left, MouseButton.Right, MouseButton.Middle];

    private readonly Window _window;
    private Vector2 _pointer = new(-1, -1);
    private RenderTargetBitmap _bitmap;
    private byte[] _pixels;
    private byte[] _previous;
    private bool _stale = true;

    public UiSurface(Control content, int width, int height)
    {
        Content = content;
        _window = new Window
        {
            Width = width,
            Height = height,
            Background = Brushes.Transparent,
            TransparencyLevelHint = [WindowTransparencyLevel.Transparent],
            Content = content,
        };
        _window.Show();
        Width = width;
        Height = height;
        _bitmap = NewBitmap(width, height);
        _pixels = new byte[width * height * 4];
        _previous = new byte[_pixels.Length];
    }

    /// <summary>The controls it shows.</summary>
    public Control Content { get; }

    public int Width { get; private set; }

    public int Height { get; private set; }

    /// <summary>The smallest rectangle holding every pixel the last drawing changed: all of it after a resize, empty when nothing changed.</summary>
    public PixelRect Changed { get; private set; }

    /// <summary>Whether the pointer is over one of its controls, so the game leaves the mouse's buttons to it.</summary>
    public bool CapturesPointer { get; private set; }

    /// <summary>The last drawing: BGRA rows of <see cref="Width"/> pixels, tightly packed, alpha premultiplied.</summary>
    public ReadOnlySpan<byte> Pixels => _pixels;

    public void Resize(int width, int height)
    {
        if (width == Width && height == Height)
        {
            return;
        }

        Width = width;
        Height = height;
        _window.Width = width;
        _window.Height = height;
        _bitmap.Dispose();
        _bitmap = NewBitmap(width, height);
        _pixels = new byte[width * height * 4];
        _previous = new byte[_pixels.Length];
        _stale = true;
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Hands the frame's mouse and typed text to the controls and runs Avalonia's queued work.</summary>
    public void Update(IInputState input)
    {
        Point point = new(input.MousePosition.X, input.MousePosition.Y);
        if (input.MousePosition != _pointer)
        {
            _pointer = input.MousePosition;
            _window.MouseMove(point, RawInputModifiers.None);
        }

        foreach (MouseButton button in Buttons)
        {
            Avalonia.Input.MouseButton avaloniaButton = ToAvalonia(button);
            if (input.WasPressed(button))
            {
                _window.MouseDown(point, avaloniaButton, RawInputModifiers.None);
            }

            if (input.WasReleased(button))
            {
                _window.MouseUp(point, avaloniaButton, RawInputModifiers.None);
            }
        }

        if (input.ScrollDelta != 0)
        {
            Avalonia.Vector delta = new(0, input.ScrollDelta);
            _window.MouseWheel(point, delta, RawInputModifiers.None);
        }

        foreach ((Silk.NET.Input.Key key, Key avaloniaKey) in UiKeys.Map)
        {
            if (input.WasPressed(key))
            {
                _window.KeyPress(avaloniaKey, RawInputModifiers.None, PhysicalKey.None, null);
            }

            if (input.WasReleased(key))
            {
                _window.KeyRelease(avaloniaKey, RawInputModifiers.None, PhysicalKey.None, null);
            }
        }

        if (input.TypedText.Length > 0)
        {
            _window.KeyTextInput(input.TypedText);
        }

        Dispatcher.UIThread.RunJobs();
        CapturesPointer = IsOverControl(point);
    }

    /// <summary>Draws the controls into <see cref="Pixels"/>; returns whether they look different from the last drawing, and where in <see cref="Changed"/>.</summary>
    public bool Draw()
    {
        Dispatcher.UIThread.RunJobs();
        _bitmap.Render(_window);
        (_previous, _pixels) = (_pixels, _previous);
        PixelRect area = new(0, 0, Width, Height);
        fixed (byte* pixels = _pixels)
        {
            _bitmap.CopyPixels(area, (nint)pixels, _pixels.Length, Width * 4);
        }

        if (_stale)
        {
            Changed = new PixelRect(0, 0, Width, Height);
        }
        else
        {
            Changed = FindChanged();
        }

        _stale = false;
        return Changed.Width > 0;
    }

    public void Dispose()
    {
        _bitmap.Dispose();
        _window.Close();
        Dispatcher.UIThread.RunJobs();
    }

    private PixelRect FindChanged()
    {
        int stride = Width * 4;
        int top = -1;
        int bottom = -1;
        int left = Width;
        int right = -1;
        for (int y = 0; y < Height; y++)
        {
            ReadOnlySpan<byte> row = _pixels.AsSpan(y * stride, stride);
            ReadOnlySpan<byte> before = _previous.AsSpan(y * stride, stride);
            int first = row.CommonPrefixLength(before);
            if (first == stride)
            {
                continue;
            }

            if (top < 0)
            {
                top = y;
            }

            bottom = y;
            left = Math.Min(left, first / 4);
            int last = FindLastDifference(row, before);
            right = Math.Max(right, last / 4);
        }

        if (top < 0)
        {
            return default;
        }

        return new PixelRect(left, top, right - left + 1, bottom - top + 1);
    }

    /// <summary>The last byte at which two rows of the same length differ, comparing from the end in blocks.</summary>
    private static int FindLastDifference(ReadOnlySpan<byte> row, ReadOnlySpan<byte> before)
    {
        const int Block = 64;
        int end = row.Length;
        while (end > 0)
        {
            int start = Math.Max(0, end - Block);
            if (!row[start..end].SequenceEqual(before[start..end]))
            {
                for (int index = end - 1; index >= start; index--)
                {
                    if (row[index] != before[index])
                    {
                        return index;
                    }
                }
            }

            end = start;
        }

        return -1;
    }

    private static RenderTargetBitmap NewBitmap(int width, int height)
    {
        PixelSize size = new(width, height);
        return new RenderTargetBitmap(size);
    }

    private bool IsOverControl(Point point)
    {
        IInputElement? hit = _window.InputHitTest(point);
        if (hit is not Visual visual)
        {
            return false;
        }

        return visual != Content && Content.IsVisualAncestorOf(visual);
    }

    private static Avalonia.Input.MouseButton ToAvalonia(MouseButton button)
    {
        switch (button)
        {
            case MouseButton.Right:
                return Avalonia.Input.MouseButton.Right;
            case MouseButton.Middle:
                return Avalonia.Input.MouseButton.Middle;
            default:
                return Avalonia.Input.MouseButton.Left;
        }
    }
}
