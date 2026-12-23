using System;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;

namespace Straylight.Editor.Plants;

/// <summary>The plant turning in its wind and season, drawn again thirty times a second while it is shown.</summary>
public sealed partial class PlantEditorView : UserControl
{
    private const double Seconds = 1.0 / 30;

    private readonly DispatcherTimer _timer = new DispatcherTimer();

    public PlantEditorView()
    {
        InitializeComponent();
        _timer.Interval = TimeSpan.FromSeconds(Seconds);
        _timer.Tick += HandleTick;
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _timer.Start();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _timer.Stop();
        base.OnDetachedFromVisualTree(e);
    }

    private void HandleTick(object? sender, EventArgs e)
    {
        PlantEditorViewModel? editor = DataContext as PlantEditorViewModel;
        TopLevel? window = TopLevel.GetTopLevel(this);
        if (editor is null || window is null || Bounds.Width < 1 || Bounds.Height < 1)
        {
            return;
        }

        int width = (int)(Bounds.Width * window.RenderScaling);
        int height = (int)(Bounds.Height * window.RenderScaling);
        editor.Draw((float)Seconds, width, height);
    }
}
