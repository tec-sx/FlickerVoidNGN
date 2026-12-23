using System;

using Straylight.Editor.Viewports;
using Straylight.Engine.Services.Logging;

namespace Straylight.Editor.Tests.Viewports;

[Collection(GameCollection.Name)]
public sealed class ViewportViewModelFailedFrameTests : IDisposable
{
    private readonly ViewportViewModelGreyboxTestsBuilder _builder = new ViewportViewModelGreyboxTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void AFrameThatThrewIsToldInTheStatusBar()
    {
        ViewportViewModel viewport = _builder.Build();

        viewport.TellFailedFrame(new NotSupportedException("No such thing."));

        viewport.Status.Should().Be("The view could not be drawn: No such thing.");
    }

    [Fact]
    public void FramesThatFailAlikeAreLoggedOnceUntilOneIsDrawn()
    {
        ViewportViewModel viewport = _builder.Build();
        Log log = viewport.Scene.View.Game.Engine.Log;
        NotSupportedException exception = new NotSupportedException("No such thing.");
        long before = log.Problems;

        viewport.TellFailedFrame(exception);
        viewport.TellFailedFrame(exception);
        long alike = log.Problems - before;
        viewport.FrameDrawn();
        viewport.TellFailedFrame(exception);
        long again = log.Problems - before;

        alike.Should().Be(1);
        again.Should().Be(2);
    }
}
