using System.Numerics;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Embedding;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;

using FlickerVoid.Engine.Platform.Input;

using MouseButton = Silk.NET.Input.MouseButton;

namespace FlickerVoid.Engine.Ui.Surfaces;

/// <summary>
/// The game's interface as Avalonia controls under a root that stands in for a window and that Avalonia never paints
/// (<see cref="UiRoot"/>): the game's mouse and keys are handed to it each frame, and it is drawn into memory, transparent where it
/// has no controls, for the frame to draw over the scene. Each part is drawn on its own (<see cref="UiLayer"/>), straight into a
/// bitmap its size: the parts are what is left after going down through the containers that cover the whole surface and draw nothing
/// themselves, such as the panel holding the HUD and the HUD's own grid, so the minimap, the quest tracker and the dialogue box are
/// each a part and an idle HUD costs their pixels, not the surface's. The parts are put together into one drawing only where one
/// changed, and the surface tells where that is, so only that part is uploaded again. A part is drawn only inside its own bounds:
/// Avalonia cuts off what a control draws outside them, such as a shadow or a frame's ticks, so controls keep their drawing inside.
/// </summary>
public sealed class UiSurface : IPointerCapture, IDisposable
{
    private static readonly MouseButton[] Buttons = [MouseButton.Left, MouseButton.Right, MouseButton.Middle];

    private readonly UiRoot _root;
    private readonly EmbeddableControlRoot _top;
    private Vector2 _pointer = new(-1, -1);
    private readonly Dictionary<Visual, UiLayer> _layers = [];
    private readonly List<UiLayer> _order = [];
    private readonly List<UiLayer> _gone = [];
    private byte[] _pixels;
    private bool _stale = true;

    public UiSurface(Control content, int width, int height)
    {
        Content = content;
        Size size = new(width, height);
        _root = new UiRoot(size);
        _top = new EmbeddableControlRoot(_root) { Background = null, Content = content };
        _top.Prepare();
        _top.StartRendering();
        Width = width;
        Height = height;
        _pixels = new byte[width * height * 4];
        Settle();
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
        Size size = new(width, height);
        _root.Resize(size);
        _pixels = new byte[width * height * 4];
        _stale = true;
        Settle();
    }

    /// <summary>Hands the frame's mouse, keys and typed text to the controls, as they were last drawn, and runs Avalonia's queued work.</summary>
    public void Update(IInputState input)
    {
        Point point = new(input.MousePosition.X, input.MousePosition.Y);
        if (input.MousePosition != _pointer)
        {
            _pointer = input.MousePosition;
            _root.MovePointer(point);
        }

        foreach (MouseButton button in Buttons)
        {
            Avalonia.Input.MouseButton avaloniaButton = ToAvalonia(button);
            if (input.WasPressed(button))
            {
                _root.PressButton(point, avaloniaButton);
            }

            if (input.WasReleased(button))
            {
                _root.ReleaseButton(point, avaloniaButton);
            }
        }

        if (input.ScrollDelta != 0)
        {
            Avalonia.Vector delta = new(0, input.ScrollDelta);
            _root.Scroll(point, delta);
        }

        foreach ((Silk.NET.Input.Key key, Key avaloniaKey) in UiKeys.Map)
        {
            if (input.WasPressed(key))
            {
                _root.PressKey(avaloniaKey);
            }

            if (input.WasReleased(key))
            {
                _root.ReleaseKey(avaloniaKey);
            }
        }

        if (input.TypedText.Length > 0)
        {
            _root.Type(input.TypedText);
        }

        Settle();
        CapturesPointer = IsOverControl(point);
    }

    /// <summary>Draws the controls into <see cref="Pixels"/>; returns whether they look different from the last drawing, and where in <see cref="Changed"/>.</summary>
    public bool Draw()
    {
        Settle();
        foreach (UiLayer layer in _layers.Values)
        {
            layer.Found = false;
        }

        _order.Clear();
        PixelRect changed = default;
        Collect(Content, ref changed);
        foreach (UiLayer layer in _layers.Values)
        {
            if (!layer.Found)
            {
                _gone.Add(layer);
            }
        }

        foreach (UiLayer layer in _gone)
        {
            changed = UiLayer.Union(changed, layer.Bounds);
            _layers.Remove(layer.Visual);
            layer.Dispose();
        }

        _gone.Clear();
        PixelRect surface = new(0, 0, Width, Height);
        if (_stale)
        {
            changed = surface;
        }

        changed = changed.Intersect(surface);
        _stale = false;
        Changed = changed;
        if (changed.Width <= 0 || changed.Height <= 0)
        {
            Changed = default;
            return false;
        }

        Compose(changed);
        return true;
    }

    public void Dispose()
    {
        foreach (UiLayer layer in _layers.Values)
        {
            layer.Dispose();
        }

        _top.Dispose();
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>
    /// Runs Avalonia's queued work and has it note where the controls now are, which is what it finds the control under a point by.
    /// It notes that on a tick of its render timer, and takes one change at a time: the first tick is for a change still waiting, the
    /// second for the one the queued work made.
    /// </summary>
    private static void Settle()
    {
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
    }

    /// <summary>Goes down through the containers that cover the surface and draw nothing, drawing what it finds as parts, in Avalonia's drawing order.</summary>
    private void Collect(Visual visual, ref PixelRect changed)
    {
        if (!visual.IsVisible)
        {
            return;
        }

        PixelRect bounds = GetPixelBounds(visual);
        if (IsEmptyContainer(visual) && Covers(bounds))
        {
            foreach (Visual child in GetChildrenInDrawingOrder(visual))
            {
                Collect(child, ref changed);
            }

            return;
        }

        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return;
        }

        if (!_layers.TryGetValue(visual, out UiLayer? layer))
        {
            layer = new UiLayer(visual);
            _layers.Add(visual, layer);
        }

        layer.Found = true;
        _order.Add(layer);
        PixelRect drawn = layer.Draw(bounds);
        changed = UiLayer.Union(changed, drawn);
    }

    /// <summary>The children as Avalonia draws them: by ZIndex where one of them has one, and as they were added where that is the same.</summary>
    private static IEnumerable<Visual> GetChildrenInDrawingOrder(Visual visual)
    {
        IEnumerable<Visual> children = visual.GetVisualChildren();
        foreach (Visual child in children)
        {
            if (child.ZIndex != 0)
            {
                return children.OrderBy(sibling => sibling.ZIndex);
            }
        }

        return children;
    }

    /// <summary>Where its layout puts the visual, in whole pixels: its own transform is part of its drawing, inside these bounds.</summary>
    private PixelRect GetPixelBounds(Visual visual)
    {
        Visual? parent = visual.GetVisualParent();
        Point? corner = parent?.TranslatePoint(visual.Bounds.Position, _top);
        if (corner is not { } position)
        {
            return default;
        }

        int x = (int)Math.Floor(position.X);
        int y = (int)Math.Floor(position.Y);
        int width = (int)Math.Ceiling(visual.Bounds.Width);
        int height = (int)Math.Ceiling(visual.Bounds.Height);
        return new PixelRect(x, y, width, height);
    }

    private bool Covers(PixelRect bounds)
    {
        return bounds.X <= 0 && bounds.Y <= 0 && bounds.Right >= Width && bounds.Bottom >= Height;
    }

    /// <summary>Whether the visual only holds others: no background, border, transform, clip or fading of its own.</summary>
    private static bool IsEmptyContainer(Visual visual)
    {
        if (visual.Opacity < 1 || visual.RenderTransform is not null || visual.Clip is not null || visual.OpacityMask is not null)
        {
            return false;
        }

        switch (visual)
        {
            case Panel panel:
                return panel.Background is null;
            case Border border:
                return border.Background is null && border.BorderBrush is null;
            case ContentPresenter presenter:
                return presenter.Background is null && presenter.BorderBrush is null;
            case TemplatedControl control:
                return control.Background is null && control.BorderBrush is null;
            default:
                return false;
        }
    }

    /// <summary>Clears the area and draws over it, in order, the parts that reach into it.</summary>
    private void Compose(PixelRect area)
    {
        int stride = Width * 4;
        for (int y = area.Y; y < area.Bottom; y++)
        {
            _pixels.AsSpan((y * stride) + (area.X * 4), area.Width * 4).Clear();
        }

        for (int index = 0; index < _order.Count; index++)
        {
            UiLayer layer = _order[index];
            PixelRect part = layer.Bounds.Intersect(area);
            if (part.Width <= 0 || part.Height <= 0)
            {
                continue;
            }

            bool alone = !IsOverlapped(index, part);
            int layerStride = layer.Bounds.Width * 4;
            for (int y = part.Y; y < part.Bottom; y++)
            {
                int from = ((y - layer.Bounds.Y) * layerStride) + ((part.X - layer.Bounds.X) * 4);
                ReadOnlySpan<byte> source = layer.Pixels.AsSpan(from, part.Width * 4);
                Span<byte> destination = _pixels.AsSpan((y * stride) + (part.X * 4), part.Width * 4);
                if (alone)
                {
                    source.CopyTo(destination);
                }
                else
                {
                    BlendOver(source, destination);
                }
            }
        }
    }

    /// <summary>Whether an earlier part reaches into the rectangle, so the part must be blended over it rather than copied.</summary>
    private bool IsOverlapped(int index, PixelRect part)
    {
        for (int earlier = 0; earlier < index; earlier++)
        {
            PixelRect overlap = _order[earlier].Bounds.Intersect(part);
            if (overlap.Width > 0 && overlap.Height > 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Puts premultiplied BGRA pixels over others.</summary>
    private static void BlendOver(ReadOnlySpan<byte> source, Span<byte> destination)
    {
        for (int index = 0; index < source.Length; index += 4)
        {
            int alpha = source[index + 3];
            if (alpha == 0)
            {
                continue;
            }

            if (alpha == 255)
            {
                source.Slice(index, 4).CopyTo(destination[index..]);
                continue;
            }

            int keep = 255 - alpha;
            for (int channel = 0; channel < 4; channel++)
            {
                int below = destination[index + channel];
                destination[index + channel] = (byte)(source[index + channel] + ((below * keep) + 127) / 255);
            }
        }
    }

    private bool IsOverControl(Point point)
    {
        IInputElement? hit = _top.InputHitTest(point);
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
