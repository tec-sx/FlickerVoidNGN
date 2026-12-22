using System;
using System.Numerics;
using AwesomeAssertions;
using Straylight.Engine.Managers.Graphics.Cameras;
using Straylight.Engine.Managers.Graphics.Rendering;
using Straylight.Engine.Managers.Graphics.Rendering.Post;
using Straylight.Extensions.Presentation.Camera.Transitions;
using Straylight.Framework.Entities;
using Straylight.Framework.Presentation.Direction;

namespace Straylight.Extensions.Presentation.Camera.Tests;

public sealed class CameraDirectorTests : IDisposable
{
    public const string Yard = """
        {
          "entities": [
            { "id": "00000000000000c1", "name": "Wide", "transform": { "position": [0, 5, 10] }, "camera": { }, "startCamera": { } },
            { "id": "00000000000000c2", "name": "Close", "transform": { "position": [0, 2, 3] }, "camera": { "fieldOfView": 30 } },
            { "id": "00000000000000c3", "name": "Top", "transform": { "position": [0, 20, 0] }, "camera": { } }
          ]
        }
        """;

    private readonly CameraExtensionTestsBuilder _builder = new CameraExtensionTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void TheScenesStartCameraGoesLiveAsPlayBegins()
    {
        _builder.WithScene(Yard).Build();
        _builder.Run();

        Entity wide = _builder.Find("00000000000000c1");
        _builder.Director.Live.Should().Be(wide);
        _builder.Direction.Shown.Should().Be(wide);
        _builder.Director.IsTransitioning.Should().BeFalse();
    }

    [Fact]
    public void ACutShowsAtOnceAndTellsTheCameraLiveAndTheTransitionEnded()
    {
        _builder.WithScene(Yard).Build();
        _builder.Run();
        Entity close = _builder.Find("00000000000000c2");

        int number = _builder.Director.Switch(close, CameraTransition.Cut());
        _builder.Run();

        _builder.Direction.Shown.Should().Be(close);
        _builder.Director.Count.Should().Be(1, "a switch takes the live camera's place");
        ReadOnlySpan<CameraEvent> events = _builder.Director.Events;
        events.Length.Should().Be(2);
        events[0].Type.Should().Be(CameraEventType.Live);
        events[0].Camera.Should().Be(close);
        events[1].Type.Should().Be(CameraEventType.TransitionEnded);
        events[1].Number.Should().Be(number);
        _builder.Director.HasEnded(number).Should().BeTrue();
    }

    [Fact]
    public void APushHoldsTheLiveCameraUnderAndAPopGoesBackToItButNeverPastTheLast()
    {
        _builder.WithScene(Yard).Build();
        _builder.Run();
        Entity wide = _builder.Find("00000000000000c1");
        Entity close = _builder.Find("00000000000000c2");

        _builder.Director.Push(close, CameraTransition.Cut());
        _builder.Run();
        Entity pushed = _builder.Direction.Shown;
        _builder.Director.Pop(CameraTransition.Cut());
        _builder.Run();
        int none = _builder.Director.Pop(CameraTransition.Cut());

        pushed.Should().Be(close);
        _builder.Direction.Shown.Should().Be(wide);
        none.Should().Be(0);
        _builder.Director.Count.Should().Be(1);
    }

    [Fact]
    public void ABlendMovesThePictureOverItsSecondsAndEndsOnTheCamera()
    {
        _builder.WithScene(Yard).Build();
        _builder.Run();
        Entity close = _builder.Find("00000000000000c2");
        CameraTransition blend = CameraTransition.Blend(1);
        blend.Ease = Straylight.Framework.Curves.EaseType.Linear;

        int number = _builder.Director.Switch(close, in blend);
        _builder.Run(0.5f);
        CameraSetup half = _builder.Direction.Picture;
        bool halfway = _builder.Director.HasEnded(number);
        _builder.Run(0.56f);

        half.Position.Y.Should().BeInRange(3.3f, 3.7f, "half way from 5 to 2 high");
        half.Projection.FieldOfView.Should().BeInRange(40, 50);
        halfway.Should().BeFalse();
        _builder.Director.HasEnded(number).Should().BeTrue();
        _builder.Direction.Picture.Position.Should().Be(new Vector3(0, 2, 3));
    }

    [Fact]
    public void AFadeGoesDarkCutsWhileDarkAndComesBack()
    {
        _builder.WithScene(Yard).Build();
        _builder.Run();
        Entity wide = _builder.Find("00000000000000c1");
        Entity close = _builder.Find("00000000000000c2");
        CameraTransition fade = CameraTransition.Fade(0.4f, 0.6f);
        fade.Color = new Vector3(1, 0, 0);

        _builder.Director.Switch(close, in fade);
        _builder.Run(0.2f);
        ScreenTransition going = _builder.Director.Transition;
        Entity before = _builder.Direction.Shown;
        _builder.Run(0.26f);
        Entity dark = _builder.Direction.Shown;
        _builder.Run(0.3f);
        float coming = _builder.Director.Transition.Fade;
        _builder.Run(0.46f);

        going.Fade.Should().BeInRange(0.4f, 0.6f);
        going.FadeColor.Should().Be(new Vector3(1, 0, 0));
        before.Should().Be(wide, "the old camera shows while the picture goes dark");
        dark.Should().Be(close);
        coming.Should().BeInRange(0.4f, 0.6f);
        _builder.Director.Transition.Fade.Should().Be(0);
        _builder.Director.IsTransitioning.Should().BeFalse();
    }

    [Fact]
    public void ADissolveShowsTheNewCameraAFrameLaterUnderTheOldPictureMeltingAway()
    {
        _builder.WithScene(Yard).Build();
        _builder.Run();
        Entity wide = _builder.Find("00000000000000c1");
        Entity close = _builder.Find("00000000000000c2");

        _builder.Director.Switch(close, CameraTransition.Dissolve(1));
        _builder.Run();
        Entity held = _builder.Direction.Shown;
        _builder.Run();
        Entity next = _builder.Direction.Shown;
        float first = _builder.Director.Transition.Dissolve;
        _builder.Run(0.5f);
        float half = _builder.Director.Transition.Dissolve;
        _builder.Run(0.56f);

        held.Should().Be(wide, "the old picture is kept as it is drawn once more");
        next.Should().Be(close);
        first.Should().Be(1);
        half.Should().BeInRange(0.45f, 0.55f);
        _builder.Director.Transition.Dissolve.Should().Be(0);
    }

    [Fact]
    public void ASwitchDuringABlendBlendsOnFromThePictureShown()
    {
        _builder.WithScene(Yard).Build();
        _builder.Run();
        Entity close = _builder.Find("00000000000000c2");
        Entity top = _builder.Find("00000000000000c3");

        _builder.Director.Switch(close, CameraTransition.Blend(1));
        _builder.Run(0.5f);
        Vector3 shown = _builder.Direction.Picture.Position;
        _builder.Director.Switch(top, CameraTransition.Blend(1));
        _builder.Run();

        Vector3.Distance(_builder.Direction.Picture.Position, shown).Should().BeLessThan(0.1f, "the new blend starts where the picture was");
    }

    [Fact]
    public void AFadeOfTheScreenAloneLiesOverThePictureAndBack()
    {
        _builder.WithScene(Yard).Build();
        _builder.Run();

        int number = _builder.Director.FadeScreen(Vector3.Zero, 1, 0.5f);
        _builder.Run(0.52f);
        float dark = _builder.Director.Transition.Fade;
        bool ended = _builder.Director.HasEnded(number);
        _builder.Director.FadeScreen(Vector3.Zero, 0, 0);
        _builder.Run();

        dark.Should().Be(1);
        ended.Should().BeTrue();
        _builder.Director.Transition.Fade.Should().Be(0);
    }

    [Fact]
    public void ALiveCameraThatLeavesGivesWayToTheOneUnder()
    {
        _builder.WithScene(Yard).Build();
        _builder.Run();
        Entity wide = _builder.Find("00000000000000c1");
        Entity close = _builder.Find("00000000000000c2");
        _builder.Director.Push(close, CameraTransition.Cut());
        _builder.Run();

        _builder.Game.Entities.Destroy(close);
        _builder.Run();
        _builder.Run();

        _builder.Director.Live.Should().Be(wide);
        _builder.Direction.Shown.Should().Be(wide);
    }

    [Fact]
    public void ASaveKeepsTheStackAndALoadCutsToTheLiveCamera()
    {
        _builder.WithScene(Yard).Build();
        _builder.Run();
        Entity close = _builder.Find("00000000000000c2");
        Entity top = _builder.Find("00000000000000c3");
        _builder.Director.Push(close, CameraTransition.Cut());
        _builder.Run();
        _builder.Save();
        _builder.Director.Switch(top, CameraTransition.Fade(1, 1));
        _builder.Run(0.5f);

        _builder.Load();
        _builder.Run();

        _builder.Director.Count.Should().Be(2);
        _builder.Direction.Shown.Should().Be(_builder.Find("00000000000000c2"));
        _builder.Director.IsTransitioning.Should().BeFalse();
        _builder.Director.Transition.Fade.Should().Be(0);
    }

    [Fact]
    public void ABlendAllocatesNothingAFrame()
    {
        _builder.WithScene(Yard).Build();
        _builder.Run();
        Entity close = _builder.Find("00000000000000c2");
        _builder.Director.Switch(close, CameraTransition.Blend(2));
        _builder.Run(0.2f);

        long before = GC.GetAllocatedBytesForCurrentThread();
        _builder.Director.Update(0.02f);
        long after = GC.GetAllocatedBytesForCurrentThread();

        (after - before).Should().Be(0);
    }

    [Fact]
    public void WithGraphicsTheTransitionIsLaidOnTheMainViewsRenderer()
    {
        _builder.WithScene(Yard).WithGraphics().Build();
        _builder.Run();
        Entity close = _builder.Find("00000000000000c2");

        _builder.Director.Switch(close, CameraTransition.Fade(0.4f, 0.4f));
        _builder.Run(0.2f);

        Renderer renderer = _builder.Game.Graphics!.MainView.Renderer;
        renderer.Transition.Fade.Should().BeInRange(0.4f, 0.6f);
    }

    [Fact]
    public void PushingTheLiveCameraAgainDoesNothing()
    {
        _builder.WithScene(Yard).Build();
        _builder.Run();
        Entity close = _builder.Find("00000000000000c2");

        _builder.Director.Push(close, CameraTransition.Cut());
        int again = _builder.Director.Push(close, CameraTransition.Cut());

        again.Should().Be(0);
        _builder.Director.Count.Should().Be(2);
    }
}
