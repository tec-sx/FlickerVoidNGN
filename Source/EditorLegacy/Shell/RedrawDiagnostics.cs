using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Rendering;

namespace FlickerVoid.EditorLegacy;

/// <summary>
/// Shows what the window draws again, for finding what redraws or lays out every frame: Ctrl+Alt+F12 turns on Avalonia's overlay of
/// the rectangles drawn each frame, then adds its frame rate and graphs of layout and render time, then turns them off.
/// </summary>
public static class RedrawDiagnostics
{
    public const RendererDebugOverlays Timed = RendererDebugOverlays.DirtyRects | RendererDebugOverlays.Fps | RendererDebugOverlays.LayoutTimeGraph | RendererDebugOverlays.RenderTimeGraph;

    public static void Attach(TopLevel window)
    {
        window.AddHandler(InputElement.KeyDownEvent, (_, e) => HandleKeyDown(window, e), RoutingStrategies.Tunnel);
    }

    /// <summary>The overlays shown after these on the next press.</summary>
    public static RendererDebugOverlays Next(RendererDebugOverlays shown)
    {
        if (shown == RendererDebugOverlays.None)
        {
            return RendererDebugOverlays.DirtyRects;
        }

        if (shown == RendererDebugOverlays.DirtyRects)
        {
            return Timed;
        }

        return RendererDebugOverlays.None;
    }

    private static void HandleKeyDown(TopLevel window, KeyEventArgs e)
    {
        if (e.Key != Key.F12 || e.KeyModifiers != (KeyModifiers.Control | KeyModifiers.Alt))
        {
            return;
        }

        RendererDiagnostics diagnostics = window.RendererDiagnostics;
        diagnostics.DebugOverlays = Next(diagnostics.DebugOverlays);
        e.Handled = true;
    }
}
