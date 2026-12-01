using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Rendering.SceneGraph;

namespace FlickerVoid.Engine.Ui.Tests.Surfaces;

/// <summary>A control that counts how often what it draws is painted onto pixels, by whoever paints it.</summary>
internal sealed class PaintCounter : Control
{
    public int Painted { get; private set; }

    public override void Render(DrawingContext context)
    {
        Rect bounds = new(Bounds.Size);
        Operation operation = new(this, bounds);
        context.Custom(operation);
    }

    private sealed class Operation(PaintCounter owner, Rect bounds) : ICustomDrawOperation
    {
        public Rect Bounds { get; } = bounds;

        public bool HitTest(Point p) => false;

        public void Render(ImmediateDrawingContext context) => owner.Painted++;

        public bool Equals(ICustomDrawOperation? other) => false;

        public void Dispose()
        {
        }
    }
}
