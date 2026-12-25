using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;

using Straylight.Editor.Inspector;

namespace Straylight.Editor.Tests.Controls;

internal sealed class DragNumberBoxTestsBuilder
{
    public Window Window { get; private set; } = null!;
    public DragNumberBox Box { get; private set; } = null!;

    public void Show()
    {
        Box = new DragNumberBox { Value = 1.123456, Step = 0.1 };
        Window = new Window { Width = 190, Height = 30, Content = Box };
        Window.Show();
        Window.UpdateLayout();
    }

    public void Start(double x)
    {
        Point point = new Point(x, 15);
        Window.MouseMove(point);
        Window.MouseDown(point, MouseButton.Left);
    }

    public void Release(double x)
    {
        Point point = new Point(x, 15);
        Window.MouseUp(point, MouseButton.Left);
    }
}
