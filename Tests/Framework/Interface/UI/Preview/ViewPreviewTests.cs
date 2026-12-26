using System.Numerics;
using Straylight.Engine.Input;

namespace Straylight.Framework.UI.Tests.Preview;

/// <summary>A view tried in place of the game's interface: on screens of other sizes, with the devices its own.</summary>
public sealed class ViewPreviewTests
{
    [Fact]
    public void AViewIsFoundByItsNameAndShownWithoutItsModel()
    {
        using UIManagerTestsBuilder builder = new UIManagerTestsBuilder();
        builder.Build();
        RingModel ring = new RingModel();
        builder.Show(ring);

        builder.UI.Preview.Open("ring");
        builder.Frame();
        builder.Click(50, 50);

        builder.UI.Preview.Views.Should().Contain("Ring.slview").And.BeInAscendingOrder(StringComparer.Ordinal);
        builder.UI.Preview.Path.Should().Be("Ring.slview");
        builder.UI.Shown.Should().BeSameAs(builder.UI.Preview.Screen);
        builder.UI.Preview.Samples.Ran.Should().Be("Ring");
        ring.Rings.Should().Be(0);
    }

    [Fact]
    public void TheGameGetsNeitherItsMouseNorItsKeysUntilItIsClosed()
    {
        using UIManagerTestsBuilder builder = new UIManagerTestsBuilder();
        Game game = builder.Build();
        builder.UI.Preview.Open("Spot");
        builder.Frame();

        Use(builder, game).Should().Be((false, false));

        builder.UI.Preview.Close();
        builder.Frame();
        builder.UI.Shown.Should().BeSameAs(builder.UI.Screen);
        Use(builder, game).Should().Be((true, true));
    }

    [Fact]
    public void AViewIsTriedOnAnotherScreenAsLargeAsTheWindowAllows()
    {
        using UIManagerTestsBuilder builder = new UIManagerTestsBuilder();
        builder.Build();
        builder.UI.Preview.Open("Ring");
        builder.UI.Preview.Display = new Vector2(3840, 2400);
        builder.Frame();

        builder.UI.Preview.Screen.Size.Should().Be(new Vector2(1920, 1200));
        builder.UI.Preview.Area.Should().Be(new Vector2(1152, 720));
        builder.UI.Preview.Corner.Should().Be(new Vector2(64, 0));

        // The button's 300 by 150 are 180 by 90 there, from the corner on.
        builder.Click(60, 45);
        builder.UI.Preview.Samples.Runs.Should().Be(0);
        builder.Click(240, 85);
        builder.UI.Preview.Samples.Runs.Should().Be(1);

        builder.UI.Preview.Display = new Vector2(1024, 576);
        builder.UI.Preview.Size = 2;
        builder.Frame();
        builder.UI.Preview.Area.Should().Be(new Vector2(1024, 576));
        builder.UI.Preview.Screen.Size.X.Should().BeApproximately(960, 0.01f);
    }

    [Fact]
    public void ItKeepsBesideWhatLiesOverIt()
    {
        using UIManagerTestsBuilder builder = new UIManagerTestsBuilder();
        builder.Build();
        builder.UI.Preview.Open("Ring");

        builder.UI.Preview.KeepOff(new Vector2(0, 40), new Vector2(300, 600), 1280, 20);
        builder.UI.Preview.KeepOff(new Vector2(1080, 40), new Vector2(200, 600), 1280, 20);
        builder.Frame();

        // 780 pixels of the 1280 are free, so all of it shows at that part of its size.
        builder.UI.Preview.Area.X.Should().Be(780);
        builder.UI.Preview.Corner.X.Should().Be(300);
        builder.UI.Preview.Corner.Y.Should().BeGreaterThan(20);
        builder.UI.Preview.Screen.Size.Should().Be(builder.UI.Screen.Size);

        builder.UI.Preview.Uncover();
        builder.Frame();
        builder.UI.Preview.Area.Should().Be(new Vector2(1280, 720));
    }

    [Fact]
    public void TheArrowKeysAndEnterActOnIt()
    {
        using UIManagerTestsBuilder builder = new UIManagerTestsBuilder();
        builder.Build();
        builder.UI.Preview.Open("Buttons");
        builder.Frame();

        builder.Tap(Key.Down);
        builder.Frame();
        builder.Tap(Key.Enter);
        builder.Frame();

        builder.UI.Preview.Samples.Ran.Should().Be("Press");
    }

    [Fact]
    public void ASavedStyleKeepsWhatWasTriedAndASavedViewReadsItsSampleAgain()
    {
        using UIManagerTestsBuilder builder = new UIManagerTestsBuilder();
        builder.Build();
        builder.UI.Preview.Open("Ring");
        object? sample = builder.UI.Preview.Sample;

        builder.UI.Preview.Reload(["Ring.slstyle"]);
        builder.UI.Preview.Sample.Should().BeSameAs(sample);

        builder.UI.Preview.Reload(["Ring.slsample"]);
        builder.UI.Preview.Sample.Should().NotBeSameAs(sample).And.NotBeNull();
    }

    [Fact]
    public void ACheckShowsEveryViewAndGivesTheScreenBack()
    {
        using UIManagerTestsBuilder builder = new UIManagerTestsBuilder();
        builder.Build();

        int count = builder.UI.CheckViews();

        count.Should().Be(builder.UI.Preview.Views.Count).And.BeGreaterThan(5);
        builder.UI.Shown.Should().BeSameAs(builder.UI.Screen);
        builder.UI.Preview.Screen.Views.Should().BeEmpty();
    }

    [Fact]
    public void APageOverTheViewsKeepsTheirMouse()
    {
        using UIManagerTestsBuilder builder = new UIManagerTestsBuilder();
        Game game = builder.Build();
        RingModel ring = new RingModel();
        builder.Show(ring);
        builder.Frame();

        game.Input!.Pointer.TellOver(true);
        builder.Click(50, 50);
        ring.Rings.Should().Be(0);

        game.Input.Pointer.TellOver(false);
        builder.Click(50, 50);
        ring.Rings.Should().Be(1);
    }

    private static (bool Button, bool Key) Use(UIManagerTestsBuilder builder, Game game)
    {
        builder.Point(1000, 600);
        builder.Press(MouseButton.Left);
        builder.Press(Key.E);
        builder.Frame();
        (bool, bool) pressed = (game.Input!.WasPressed(builder.Tag("Input.Use")), game.Input.WasPressed(builder.Tag("Input.Interact")));
        builder.Release(MouseButton.Left);
        builder.Release(Key.E);
        builder.Frame();
        return pressed;
    }
}
