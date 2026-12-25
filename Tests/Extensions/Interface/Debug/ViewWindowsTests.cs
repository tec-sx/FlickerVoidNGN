using System.Numerics;
using Straylight.Engine.Input;
using Straylight.Framework;
using Straylight.Framework.Elements.Markup;
using Straylight.Framework.UI.Preview;

namespace Straylight.Extensions.Debug.Tests;

/// <summary>The windows about the views: the list with the view shown beside it, the one that tells why a thing looks so, and the card for mistakes.</summary>
public sealed class ViewWindowsTests : IDisposable
{
    private readonly DebugExtensionTestsBuilder _builder = new DebugExtensionTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void TheListKeepsTheViewBesideItUntilThePageIsHidden()
    {
        Game game = _builder.WithViews().Shown().Build();
        ViewPreview preview = game.UI!.Preview;
        _builder.Window("Views").IsOpen = true;

        _builder.Run(3);
        float beside = preview.Corner.X;
        _builder.Tap(Key.F1);
        _builder.Run();

        beside.Should().BeGreaterThan(500);
        preview.Corner.Should().Be(Vector2.Zero);
        preview.Area.Should().Be(new Vector2(1600, 900));
        _builder.Errors().Should().Be(0);
    }

    [Fact]
    public void AClickOnWhatIsPickedChoosesItAndIsNotTheViews()
    {
        Game game = _builder.WithViews().Shown().Build();
        ViewPreview preview = game.UI!.Preview;
        InspectorWindow inspector = (InspectorWindow)_builder.Window("Inspector");
        inspector.IsOpen = true;
        _builder.Run(2);
        inspector.Pick();
        _builder.Run();

        Vector2 ring = preview.Corner + new Vector2(20, 30);
        Click(game, ring);
        bool isPicking = inspector.TakesMouse;
        int runs = preview.Samples.Runs;
        Click(game, ring);

        isPicking.Should().BeFalse();
        runs.Should().Be(0);
        preview.Samples.Runs.Should().Be(1, "the click after it is the view's again");
        _builder.Errors().Should().Be(0);
    }

    [Fact]
    public void AMistakeComesUpThoughThePageIsHiddenAndStaysClosedUntilThereIsAnother()
    {
        Game game = _builder.WithViews().Build();
        _builder.Run(2);
        bool before = _builder.Page.HasDrawData;

        game.UI!.Views.Problems.Add(new MarkupException("Sign.slview", 2, 1, "Colum is no element."));
        _builder.Run();
        bool shown = _builder.Page.HasDrawData;
        _builder.Window("Problems").IsOpen = false;
        _builder.Run(2);
        bool closed = !_builder.Page.HasDrawData;
        game.UI.Views.Problems.Add(new MarkupException("Sign.slview", 3, 1, "Txt is no element."));
        _builder.Run();

        before.Should().BeFalse();
        shown.Should().BeTrue();
        closed.Should().BeTrue();
        _builder.Page.HasDrawData.Should().BeTrue();
        _builder.Page.Visible.Should().BeFalse();
    }

    // Held for a frame, as the page and the views both see it.
    private void Click(Game game, Vector2 at)
    {
        game.Engine.Input!.Events.Add(InputEvent.MouseMoved(at.X, at.Y));
        _builder.Run();
        game.Engine.Input.Events.Add(InputEvent.ButtonDown(MouseButton.Left));
        _builder.Run();
        game.Engine.Input.Events.Add(InputEvent.ButtonUp(MouseButton.Left));
        _builder.Run(2);
    }
}
