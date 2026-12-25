using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Views;
using Straylight.Framework.UI.Stages;
using Straylight.Framework.UI.Views;

namespace Straylight.Framework.UI.Tests.Stages;

/// <summary>A stage stands apart from the game, holds still while no view shows it, and turns by real time and by drags while one does.</summary>
public sealed class StageListTests : IDisposable
{
    private readonly StageListTestsBuilder _builder = new StageListTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void AStageIsItsSceneLoadedApartHeldStillUntilAViewShowsIt()
    {
        _builder.Game.WithScene("""{ "entities": [ { "id": "0000000000000a01", "name": "Yard" } ] }""");
        Stage stage = _builder.Build();
        _builder.Game.Frame();

        stage.Scene.IsApart.Should().BeTrue();
        stage.Scene.Path.Should().Be(StageListTestsBuilder.Path);
        _builder.Game.Game.Scenes.Main!.Path.Should().Be("Start.slscene");
        stage.Layer.Should().Be(StageListTestsBuilder.Layer);
        stage.Camera.Should().Be(_builder.Find(stage, 0x5701));
        stage.IsShown.Should().BeFalse();
        _builder.Stages.Count.Should().Be(1);
        _builder.Stages[0].Should().BeSameAs(stage);
        ReadOnlySpan<Entity> entities = stage.Scene.Entities;
        for (int i = 0; i < entities.Length; i++)
        {
            _builder.Game.Game.Entities.IsActive(entities[i]).Should().BeFalse();
        }
    }

    [Fact]
    public void AnActorOnAStageKeepsRealTime()
    {
        _builder.WithFile("Stages/Fox.slscene", """
            { "entities": [ { "id": "0000000000005801", "name": "Fox", "animator": { "model": "Fox.glb" } } ] }
            """);
        _builder.Start();

        Stage stage = _builder.Stages.Create("Stages/Fox.slscene", new StageDescription(StageListTestsBuilder.Layer));

        Entity fox = stage.Scene.Find(new EntityId(0x5801));
        _builder.Game.Game.Animation.Animators.IsRealTime(fox).Should().BeTrue();
    }

    [Fact]
    public void AStagesLampLightsTheStageAndNeverTheWorldWithNoPictureEither()
    {
        _builder.WithFile("Stages/Lit.slscene", """
            { "entities": [ { "id": "0000000000005901", "name": "Lamp", "transform": { "position": [0, 2, 0] }, "pointLight": { "intensity": 9, "range": 8 } } ] }
            """);
        _builder.Start();
        Stage stage = _builder.Stages.Create("Stages/Lit.slscene", new StageDescription(StageListTestsBuilder.Layer));
        _builder.ShowView(stage);
        _builder.Game.Frame();

        stage.IsShown.Should().BeTrue();
        _builder.Game.Game.Lighting.GetScene(0).PointLights.Count.Should().Be(0);
        _builder.Game.Game.Lighting.GetScene(StageListTestsBuilder.Layer).PointLights.Count.Should().Be(1);
    }

    [Fact]
    public void AStageViewShowsItsStageAtItsPlaceInPixels()
    {
        Stage stage = _builder.Build();
        _builder.ShowView(stage);

        _builder.Game.Frame();

        stage.IsShown.Should().BeTrue();
        stage.X.Should().Be(200);
        stage.Y.Should().Be(100);
        stage.Width.Should().Be(400);
        stage.Height.Should().Be(200);
        _builder.Game.Game.Entities.IsActive(_builder.Find(stage, 0x5703)).Should().BeTrue();
    }

    [Fact]
    public void AHiddenViewHoldsItsStageStillAgainLeavingWhatWasHeldStillAlone()
    {
        Stage stage = _builder.Build();
        View view = _builder.ShowView(stage);
        _builder.Game.Frame();
        Entity crate = _builder.Find(stage, 0x5703);
        Entity camera = _builder.Find(stage, 0x5701);
        _builder.Game.Game.Entities.SetActive(crate, false);

        StageListTestsBuilder.FindView(view).Visibility = Noesis.Visibility.Collapsed;
        _builder.Game.Frame();
        bool hidden = !stage.IsShown && !_builder.Game.Game.Entities.IsActive(camera);
        StageListTestsBuilder.FindView(view).Visibility = Noesis.Visibility.Visible;
        _builder.Game.Frame();

        hidden.Should().BeTrue();
        stage.IsShown.Should().BeTrue();
        _builder.Game.Game.Entities.IsActive(camera).Should().BeTrue();
        _builder.Game.Game.Entities.IsActive(crate).Should().BeFalse("the game held it still before the stage was hidden");
    }

    [Fact]
    public void ClosingTheViewHidesItsStage()
    {
        Stage stage = _builder.Build();
        View view = _builder.ShowView(stage);
        _builder.Game.Frame();

        _builder.Game.UI.Layers.Remove(view);
        _builder.Game.Frame();

        stage.IsShown.Should().BeFalse();
    }

    [Fact]
    public void TurntablesTurnByRealSecondsWhileShownEvenWithTheGamePaused()
    {
        Stage stage = _builder.Build();
        Game game = _builder.Game.Game;
        game.Pauses.Set(game.Tags.Declare("Pause.Test"), true);
        _builder.Game.Run(0.2f);
        float whileHidden = _builder.Turned(stage);
        _builder.ShowView(stage);
        _builder.Game.Frame();
        float shown = _builder.Turned(stage);

        _builder.Game.Run(0.4f);

        whileHidden.Should().Be(0);
        (_builder.Turned(stage) - shown).Should().BeApproximately(36, 0.01f);
    }

    [Fact]
    public void DraggingAcrossTheViewTurnsTheTurntablesByTheirDragSpeed()
    {
        _builder.WithFile("Stages/Still.slscene", """
            { "entities": [ { "id": "0000000000005702", "name": "Turntable", "turntable": { "dragSpeed": 0.2 } } ] }
            """);
        _builder.Start();
        Stage stage = _builder.Stages.Create("Stages/Still.slscene", new StageDescription(StageListTestsBuilder.Layer));
        _builder.ShowView(stage);
        _builder.Game.Frame();

        _builder.Drag(new Vector2(300, 200), new Vector2(400, 200));
        float dragged = _builder.Turned(stage);
        stage.Turn(-10);

        dragged.Should().BeApproximately(30, 0.01f, "100 pixels are 150 units of the layout");
        _builder.Turned(stage).Should().BeApproximately(20, 0.01f);
    }

    [Fact]
    public void DestroyingAStageUnloadsItsScene()
    {
        Stage stage = _builder.Build();
        Entity crate = _builder.Find(stage, 0x5703);

        _builder.Stages.Destroy(stage);
        _builder.Game.Frame();

        stage.Scene.IsLoaded.Should().BeFalse();
        _builder.Game.Game.Entities.IsAlive(crate).Should().BeFalse();
        _builder.Stages.Count.Should().Be(0);
        Action again = () => _builder.Stages.Destroy(stage);
        again.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void AStageTakesALayerOfItsOwn()
    {
        _builder.Build();

        Action world = () => _builder.Stages.Create(StageListTestsBuilder.Path, new StageDescription(RenderLayers.World));
        Action taken = () => _builder.Stages.Create(StageListTestsBuilder.Path, new StageDescription(StageListTestsBuilder.Layer));
        Action none = () => _builder.Stages.Create(StageListTestsBuilder.Path, new StageDescription(RenderLayers.Count));

        world.Should().Throw<ArgumentException>();
        taken.Should().Throw<ArgumentException>();
        none.Should().Throw<ArgumentOutOfRangeException>();
        _builder.Stages.Count.Should().Be(1);
    }

    [Fact]
    public void AStagesFloorStandsInNobodysWay()
    {
        _builder.Game.ExpectingProblems();
        _builder.WithFile("Stages/Floor.slscene", """
            { "entities": [
              { "id": "0000000000000001", "name": "Floor", "transform": { "position": [5, 4, 5] }, "rigidBody": { "shape": { "box": [2, 0.1, 2] } } },
              { "id": "0000000000000002", "name": "Plinth", "transform": { "position": [5, 3, 5] }, "solid": { "box": [2, 1, 2] } } ] }
            """);
        _builder.Game.WithScene("""
            { "entities": [ { "id": "0000000000000001", "name": "Ground", "transform": { "position": [0, -0.1, 0] }, "rigidBody": { "shape": { "box": [20, 0.1, 20] } } } ] }
            """);
        _builder.Start();

        _builder.Stages.Create("Stages/Floor.slscene", new StageDescription(StageListTestsBuilder.Layer));
        _builder.Game.Frame();

        _builder.Game.Game.Physics.BodyCount.Should().Be(1, "the world's ground alone has a body");
    }
}
