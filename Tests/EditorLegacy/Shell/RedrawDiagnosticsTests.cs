using Avalonia.Rendering;

namespace FlickerVoid.EditorLegacy.Tests;

public sealed class RedrawDiagnosticsTests
{
    [Fact]
    public void ShowsTheRedrawnRectanglesThenTheirTimesThenNothing()
    {
        RendererDebugOverlays first = RedrawDiagnostics.Next(RendererDebugOverlays.None);
        RendererDebugOverlays second = RedrawDiagnostics.Next(first);
        RendererDebugOverlays third = RedrawDiagnostics.Next(second);

        first.Should().Be(RendererDebugOverlays.DirtyRects);
        second.Should().Be(RedrawDiagnostics.Timed);
        third.Should().Be(RendererDebugOverlays.None);
    }
}
