using System;
using System.Numerics;
using Straylight.Engine.Managers.Graphics.Cameras;
using Straylight.Framework.Entities;
using Straylight.Framework.Presentation.Direction.Cameras;
using Straylight.Framework.Presentation.Direction.Moods;

namespace Straylight.Framework.Presentation.Direction.Tests;

public sealed class DirectionManagerTests : IDisposable
{
    private const string Yard = """
        {
          "entities": [
            { "id": "00000000000000a1", "name": "Keeper", "transform": { "position": [0, 0, 0] } },
            { "id": "00000000000000c1", "name": "Wide", "transform": { "position": [0, 5, 10] }, "camera": { "lens": "Cameras/Wide.sllens" },
              "follow": { "target": "00000000000000a1", "offset": [0, 5, 10], "look": "target" } },
            { "id": "00000000000000c2", "name": "Close", "transform": { "position": [0, 2, 3] }, "camera": { "lens": "Cameras/Close.sllens" },
              "boom": {} },
            { "id": "00000000000000b1", "name": "Track", "transform": { "position": [0, 0, 0] }, "rail": { "points": [[0, 0, 0], [5, 0, 0]] } },
            { "id": "00000000000000c3", "name": "Dolly", "transform": { "position": [0, 0, 0] }, "cameraRail": { "rail": "00000000000000b1" } }
          ]
        }
        """;

    private const string Slide = """
        { "tracks": [ { "target": "Track.Position.X",
            "value": { "keys": [ { "time": 0, "value": 0, "ease": "linear" }, { "time": 1, "value": 10, "ease": "linear" } ] } } ] }
        """;

    private readonly DirectionManagerTestsBuilder _builder = new DirectionManagerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void KindsNameTheWordsTheirTextFieldsTakeSoTheEditorOffersThem()
    {
        Game game = _builder.Build();
        ComponentKind camera = game.Components.Find("camera")!;
        string[] words;

        camera.TryGetChoices("projection", out words).Should().BeTrue();
        words.Should().Equal("perspective", "orthographic");
        camera.TryGetChoices("lens", out words).Should().BeFalse();
    }

    [Fact]
    public void AGameWithoutPresentationHasNoDirectionAndReadsItsKindsAndEffectsQuietly()
    {
        _builder.WithScene(Yard).WithoutPresentation().Build();

        _builder.Apply("{ \"type\": \"shakeCamera\", \"strength\": 1 }", Entity.None, Entity.None);
        _builder.Apply("{ \"type\": \"punchCamera\" }", Entity.None, Entity.None);
        _builder.Apply("{ \"type\": \"playSequence\", \"sequence\": \"Sequences/Slide.slsequence\" }", Entity.None, Entity.None);
        _builder.Run();

        _builder.Game.Direction.Should().BeNull();
        _builder.CountWarnings().Should().Be(0, _builder.LogText());
    }

    [Fact]
    public void TheShownCamerasLensFinishesTheMoodAndChangesWithTheCameraShown()
    {
        _builder.WithScene(Yard)
            .WithFile("Cameras/Wide.sllens", "{ \"bloom\": 0.5 }")
            .WithFile("Cameras/Close.sllens", "{ \"bloom\": 0.9, \"exposure\": 2 }")
            .Build();
        DirectionManager direction = _builder.Direction;
        float bloom = direction.Mood.Current.Bloom;

        direction.Show(_builder.Find("00000000000000c1"));
        _builder.Run();
        float wide = direction.Mood.Current.Bloom;
        direction.Show(_builder.Find("00000000000000c2"));
        _builder.Run();
        float close = direction.Mood.Current.Bloom;
        direction.Show(Entity.None);
        _builder.Run();

        wide.Should().Be(0.5f);
        close.Should().Be(0.9f);
        direction.Mood.Current.Bloom.Should().Be(bloom);
        direction.Shown.IsNone.Should().BeTrue();
        _builder.LogText().Should().Contain("exposure").And.Contain("world's light", "a lens names only the lens's values");
    }

    [Fact]
    public void EffectsShakeAndPunchTheShownCameraOrTheOneNamed()
    {
        _builder.WithScene(Yard).Build();
        DirectionManager direction = _builder.Direction;
        Entity wide = _builder.Find("00000000000000c1");
        Entity close = _builder.Find("00000000000000c2");
        direction.Show(wide);

        _builder.Apply("{ \"type\": \"shakeCamera\", \"strength\": 0.8, \"seconds\": 1 }", Entity.None, Entity.None);
        _builder.Apply("{ \"type\": \"shakeCamera\", \"camera\": \"00000000000000c2\" }", Entity.None, Entity.None);
        _builder.Apply("{ \"type\": \"punchCamera\", \"amount\": 0.5 }", Entity.None, Entity.None);
        _builder.Run(0.06f);

        direction.Cameras.GetShake(wide).Should().BeGreaterThan(0.65f);
        direction.Cameras.GetShake(close).Should().BeGreaterThan(0.35f, "half a second at a half, by default");
        direction.Cameras.GetShownProjection(wide).FieldOfView.Should().BeLessThan(40);
    }

    [Fact]
    public void PlaySequencePlaysOnItsTargetAndWithoutItsFileIsAProblemOfTheFileItIsIn()
    {
        _builder.WithFile("Sequences/Slide.slsequence", Slide).Build();
        Entity gate = _builder.AddEntity(Vector3.Zero);

        _builder.Apply("{ \"type\": \"playSequence\", \"sequence\": \"Sequences/Slide.slsequence\" }", Entity.None, gate);
        _builder.Run(0.5f);
        Action reading = () => _builder.ReadEffect("{ \"type\": \"playSequence\" }");

        _builder.Game.Transforms.GetLocal(gate).Position.X.Should().BeApproximately(5, 1e-3f);
        reading.Should().Throw<Exception>().WithMessage("*sequence*");
    }

    [Fact]
    public void DirectionRunsAfterTheTransformsAndTheMoodIsBuiltLast()
    {
        _builder.Build();

        _builder.Run();

        FrameProfile profile = _builder.Game.Frame.Profile;
        int transforms = -1;
        int direction = -1;
        int mood = -1;
        for (int i = 0; i < profile.Count; i++)
        {
            string name = profile.GetName(i);
            if (name == "Transforms")
            {
                transforms = i;
            }
            else if (name == "Direction")
            {
                direction = i;
            }
            else if (name == "Mood")
            {
                mood = i;
            }
        }

        transforms.Should().BeGreaterThan(-1);
        direction.Should().Be(transforms + 1);
        mood.Should().Be(profile.Count - 1, "with no graphics nothing comes after it");
    }

    [Fact]
    public void StatisticsCountTheToolsAndWhatTheyDid()
    {
        _builder.WithScene(Yard).WithFile("Sequences/Slide.slsequence", Slide).Build();
        _builder.Direction.Sequences.Play(_builder.Direction.Library.FindSequence("Sequences/Slide.slsequence")!, _builder.Find("00000000000000a1"));

        _builder.Run();
        DirectionStatistics statistics = default;
        _builder.Direction.GetStatistics(ref statistics);

        statistics.Cameras.Should().Be(2);
        statistics.Follows.Should().Be(1);
        statistics.Booms.Should().Be(1);
        statistics.Riders.Should().Be(1);
        statistics.Sequences.Should().Be(1);
        statistics.Casts.Should().Be(1, "the boom casts its ball once a frame");
        statistics.MoodBuilds.Should().BeGreaterThan(0);
    }

    [Fact]
    public void TheCameraShownIsFoundAgainWhenALoadLaysItsSceneBack()
    {
        _builder.WithScene(Yard).WithFile("Cameras/Close.sllens", "{ \"bloom\": 0.9 }").Build();
        Entity before = _builder.Find("00000000000000c2");
        _builder.Direction.Show(before);
        _builder.Run();

        _builder.Save();
        _builder.Load();
        _builder.Run();

        Entity after = _builder.Find("00000000000000c2");
        after.Should().NotBe(before, "the load made the scene's entities anew");
        _builder.Direction.Shown.Should().Be(after);
        _builder.Direction.Mood.Current.Bloom.Should().Be(0.9f);
    }

    [Fact]
    public void ADestroyedCameraLeavesEveryTableAndIsShownNoMore()
    {
        _builder.WithScene(Yard).Build();
        Entity close = _builder.Find("00000000000000c2");
        _builder.Direction.Show(close);

        _builder.Game.Entities.Destroy(close);
        _builder.Run();

        _builder.Direction.Cameras.Has(close).Should().BeFalse();
        _builder.Direction.Booms.Has(close).Should().BeFalse();
        _builder.Direction.Shown.IsNone.Should().BeTrue();
    }

    [Fact]
    public void AViewShowsItsCamerasPoseAndACutWhenItsCameraChanges()
    {
        _builder.WithScene(Yard).WithGraphics().Build();
        DirectionManager direction = _builder.Direction;
        Entity wide = _builder.Find("00000000000000c1");
        Entity close = _builder.Find("00000000000000c2");

        direction.Show(wide);
        _builder.Run();
        CameraSetup shown = _builder.Game.Graphics!.MainView.Camera;
        long cuts = Cuts();
        direction.Show(close);
        _builder.Run();

        shown.Position.Should().Be(direction.Cameras.GetShownPosition(wide));
        shown.Projection.FieldOfView.Should().Be(50);
        _builder.Game.Graphics.MainView.Camera.Position.Should().Be(direction.Cameras.GetShownPosition(close));
        Cuts().Should().Be(cuts + 1);
        _builder.Game.Graphics.MainView.Mood.Should().BeSameAs(direction.Mood.Current);
    }

    [Fact]
    public void APictureBetweenTwoCamerasIsShownWithoutACutAndTheLensBlendsOverTheSecondsGiven()
    {
        _builder.WithScene(Yard)
            .WithFile("Cameras/Wide.sllens", "{ \"bloom\": 0.5 }")
            .WithFile("Cameras/Close.sllens", "{ \"bloom\": 0.9 }")
            .WithGraphics()
            .Build();
        DirectionManager direction = _builder.Direction;
        Entity wide = _builder.Find("00000000000000c1");
        Entity close = _builder.Find("00000000000000c2");
        direction.Show(wide);
        _builder.Run();
        CameraSetup from = direction.Picture;
        long cuts = Cuts();

        direction.ShowBetween(in from, close, 0.5f, 1);
        _builder.Run();
        CameraSetup half = _builder.Game.Graphics!.MainView.Camera;
        Vector3 closeThen = direction.Cameras.GetShownPosition(close);
        Blend(direction, in from, close, 24);
        float bloom = direction.Mood.Current.Bloom;
        Blend(direction, in from, close, 25);

        Vector3 middle = Vector3.Lerp(from.Position, closeThen, 0.5f);
        Vector3.Distance(half.Position, middle).Should().BeLessThan(0.01f);
        bloom.Should().BeGreaterThan(0.5f).And.BeLessThan(0.9f);
        _builder.Game.Graphics.MainView.Camera.Position.Should().Be(direction.Cameras.GetShownPosition(close));
        direction.Picture.Position.Should().Be(direction.Cameras.GetShownPosition(close), "the picture shown is the one last given to the view");
        direction.Mood.Current.Bloom.Should().BeApproximately(0.9f, 1e-4f);
        direction.Shown.Should().Be(close);
        Cuts().Should().Be(cuts, "a blend moves the picture there");
    }

    [Fact]
    public void ThePictureShownIsKeptWithoutGraphicsToo()
    {
        _builder.WithScene(Yard).Build();
        DirectionManager direction = _builder.Direction;
        Entity wide = _builder.Find("00000000000000c1");

        direction.Show(wide);
        _builder.Run();

        direction.Picture.Position.Should().Be(direction.Cameras.GetShownPosition(wide));
    }

    [Fact]
    public void TheTopMoodLiesOverTheLensAndIsReadAgainWhenItsFileChanges()
    {
        _builder.WithScene(Yard)
            .WithFile("Cameras/Wide.sllens", "{ \"bloom\": 0.5 }")
            .WithFile("Moods/View.slmood", "{ \"bloom\": 0.2 }")
            .Build();
        DirectionManager direction = _builder.Direction;
        direction.Show(_builder.Find("00000000000000c1"));

        direction.TopMood = "Moods/View.slmood";
        _builder.Run();
        float laid = direction.Mood.Current.Bloom;
        _builder.Files.Change("Moods/View.slmood", "{ \"bloom\": 0.7 }");
        _builder.Run();
        _builder.Run();
        float changed = direction.Mood.Current.Bloom;
        direction.TopMood = null;
        _builder.Run();

        laid.Should().BeApproximately(0.2f, 1e-6f);
        changed.Should().BeApproximately(0.7f, 1e-6f);
        direction.Mood.Current.Bloom.Should().Be(0.5f);
    }

    [Fact]
    public void AGameGivenAMoodLaysItOverAll()
    {
        _builder.WithScene(Yard)
            .WithFile("Moods/View.slmood", "{ \"exposure\": 3 }")
            .WithMood("Moods/View.slmood")
            .Build();

        _builder.Run();

        _builder.Direction.TopMood.Should().Be("Moods/View.slmood");
        _builder.Direction.Mood.Current.Exposure.Should().Be(3);
    }

    [Fact]
    public void AMoodValueOutsideWhatItTakesIsToldAndHeldAtItsEdge()
    {
        _builder.WithScene(Yard)
            .WithFile("Moods/View.slmood", "{ \"exposure\": -2, \"shadowDarkness\": 4, \"fogAnisotropy\": \"strong\" }")
            .WithMood("Moods/View.slmood")
            .Build();

        _builder.Run();

        _builder.Direction.Mood.Current.Exposure.Should().Be(0);
        _builder.Direction.Mood.Current.ShadowDarkness.Should().Be(1);
        string log = _builder.LogText();
        log.Should().Contain("Moods/View.slmood: exposure -2 is outside what it takes (at least 0), so 0 is used.");
        log.Should().Contain("Moods/View.slmood: shadowDarkness 4 is outside what it takes (from 0 to 1), so 1 is used.");
        log.Should().Contain("Moods/View.slmood: fogAnisotropy is not a number, so it is left out.");
    }

    [Fact]
    public void AKindsFieldOfTheWrongKindIsToldWithTheEntityAndItsDefaultStands()
    {
        _builder.WithScene("""
            {
              "entities": [
                { "id": "00000000000000c1", "name": "Wide", "transform": { "position": [0, 5, 10] }, "camera": { "fieldOfView": "wide", "near": -1 } }
              ]
            }
            """)
            .Build();

        _builder.Run();

        string log = _builder.LogText();
        log.Should().Contain("Wide (00000000000000c1): its camera's fieldOfView is a text, not a number, so 50 is used.");
        log.Should().Contain("Wide (00000000000000c1): its camera's near -1 is outside what it takes (from 0.001 to 10000), so 0.001 is used.");
    }

    [Fact]
    public void AListOfAKindThatIsNotOneIsTold()
    {
        _builder.WithScene("""
            {
              "entities": [
                { "id": "00000000000000c1", "name": "Wide", "camera": { }, "boom": { "layers": "world" } }
              ]
            }
            """)
            .Build();

        _builder.Run();

        _builder.LogText().Should().Contain("Wide (00000000000000c1): its boom's layers is a text, not a list, so it is left out.");
    }

    [Fact]
    public void ShowingAfterABlendToTheSameCameraIsNoCut()
    {
        _builder.WithScene(Yard).WithGraphics().Build();
        DirectionManager direction = _builder.Direction;
        Entity wide = _builder.Find("00000000000000c1");
        Entity close = _builder.Find("00000000000000c2");
        direction.Show(wide);
        _builder.Run();
        CameraSetup from = direction.Picture;
        long cuts = Cuts();

        direction.ShowBetween(in from, close, 0.5f, 0);
        _builder.Run();
        direction.Show(close);
        _builder.Run();

        Cuts().Should().Be(cuts);
    }

    // Frames of a blend at its end, the lens still blending in over its second.
    private void Blend(DirectionManager direction, in CameraSetup from, Entity camera, int frames)
    {
        for (int i = 0; i < frames; i++)
        {
            direction.ShowBetween(in from, camera, 1, 1);
            _builder.Run();
        }
    }

    private long Cuts()
    {
        DirectionStatistics statistics = default;
        _builder.Direction.GetStatistics(ref statistics);
        return statistics.Cuts;
    }
}
