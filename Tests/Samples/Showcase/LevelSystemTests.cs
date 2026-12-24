using System.Numerics;
using Straylight.Engine.Input;
using Straylight.Extensions.Camera;
using Straylight.Framework;
using Straylight.Framework.Direction.Cameras;
using Straylight.Framework.Entities;

namespace Straylight.Samples.Showcase.Tests;

/// <summary>What the visitor's keys do.</summary>
public sealed class LevelSystemTests : IDisposable
{
    private readonly LevelTestsBuilder _builder = new LevelTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Theory]
    [InlineData(Key.PageDown, "River", 14)]
    [InlineData(Key.PageUp, "Tavern", 22.5f)]
    public void PagesGoToTheLevelBesideAtItsOwnHour(Key key, string level, float hour)
    {
        Game game = _builder.Build("Valley", false);
        LevelTestsBuilder.Run(game, 2);

        Press(game, key);
        _builder.RunUntil(game, LevelsModule.GetPath(level));

        game.Clock.Hour.Should().BeApproximately(hour, 0.01f);
    }

    [Fact]
    public void TheFullStopTurnsTheHourOnAndTheCommaBack()
    {
        Game game = _builder.Build("Wood", false);
        LevelTestsBuilder.Run(game, 2);

        game.Engine.Input!.Events.Add(InputEvent.KeyDown(Key.Period));
        LevelTestsBuilder.Run(game, 60);
        game.Engine.Input.Events.Add(InputEvent.KeyUp(Key.Period));
        LevelTestsBuilder.Run(game, 1);
        float later = game.Clock.Hour;
        game.Engine.Input.Events.Add(InputEvent.KeyDown(Key.Comma));
        LevelTestsBuilder.Run(game, 30);

        later.Should().BeApproximately(10.6f, 0.02f);
        game.Clock.Hour.Should().BeApproximately(10.3f, 0.02f);
    }

    [Fact]
    public void WMovesTheCameraAheadOverTheGround()
    {
        Game game = _builder.Build("Wood", false);
        LevelTestsBuilder.Run(game, 2);
        Entity camera = game.Modules.Get<CameraExtension>().Director!.Live;
        Vector3 before = game.Transforms.GetWorldPosition(camera);

        game.Engine.Input!.Events.Add(InputEvent.KeyDown(Key.W));
        LevelTestsBuilder.Run(game, 60);

        // It looks to the north-west from above, 24 m high: a quarter of that a second.
        Vector3 moved = game.Transforms.GetWorldPosition(camera) - before;
        moved.Y.Should().Be(0);
        moved.Length().Should().BeApproximately(6, 0.2f);
        moved.X.Should().BeNegative();
        moved.Z.Should().BeNegative();
    }

    [Fact]
    public void CShowsTheNextCamera()
    {
        Game game = _builder.Build("Wood", false);
        LevelTestsBuilder.Run(game, 2);

        Press(game, Key.C);
        LevelTestsBuilder.Run(game, 5);

        Entity live = game.Modules.Get<CameraExtension>().Director!.Live;
        game.Names.GetName(live).Should().Be("Low");
    }

    [Theory]
    [InlineData("Low", MouseButton.Left)]
    [InlineData("Low", MouseButton.Right)]
    [InlineData("Above", MouseButton.Left)]
    public void DraggingTurnsTheCameraWhereItStands(string name, MouseButton button)
    {
        Game game = _builder.Build("Meadow", false);
        Entity camera = Show(game, name);
        Vector3 place = game.Transforms.GetLocal(camera).Position;
        Vector3 before = LookOf(game, camera);

        Move(game, 100, 100);
        Vector3 moved = LookOf(game, camera);
        game.Engine.Input!.Events.Add(InputEvent.ButtonDown(button));
        Move(game, 220, 100);

        // A quarter of a degree a pixel, to the right.
        moved.Should().Be(before, "the mouse alone turns nothing");
        Vector3 after = LookOf(game, camera);
        float turned = MathF.Atan2(after.X, -after.Z) - MathF.Atan2(before.X, -before.Z);
        (turned * 180 / MathF.PI).Should().BeApproximately(30, 0.1f);
        after.Y.Should().BeApproximately(before.Y, 0.001f);
        game.Transforms.GetLocal(camera).Position.Should().Be(place);
    }

    [Theory]
    [InlineData("Low", -85, 85)]
    [InlineData("Above", -85, -30)]
    public void ACameraLooksDownAndUpOnlySoFar(string name, float lowest, float highest)
    {
        Game game = _builder.Build("Meadow", false);
        Entity camera = Show(game, name);
        Move(game, 100, 100);
        game.Engine.Input!.Events.Add(InputEvent.ButtonDown(MouseButton.Left));

        Move(game, 100, 5000);
        float down = LookOf(game, camera).Y;
        Move(game, 100, -9000);
        float up = LookOf(game, camera).Y;

        (MathF.Asin(down) * 180 / MathF.PI).Should().BeApproximately(lowest, 0.1f);
        (MathF.Asin(up) * 180 / MathF.PI).Should().BeApproximately(highest, 0.1f, "one that looks down on the level stays above the ground before it");
    }

    [Fact]
    public void TheWheelZoomsInAndOutToALimit()
    {
        Game game = _builder.Build("Wood", false);
        LevelTestsBuilder.Run(game, 2);
        Entity camera = game.Modules.Get<CameraExtension>().Director!.Live;
        CameraTable cameras = game.Direction!.Cameras;

        game.Engine.Input!.Events.Add(InputEvent.Scrolled(2));
        LevelTestsBuilder.Run(game, 2);
        float nearer = cameras.GetShownProjection(camera).OrthographicHeight;
        game.Engine.Input.Events.Add(InputEvent.Scrolled(-100));
        LevelTestsBuilder.Run(game, 2);
        float farthest = cameras.GetShownProjection(camera).OrthographicHeight;

        nearer.Should().BeInRange(16, 20, "it showed 24 m");
        farthest.Should().BeApproximately(48, 0.1f);
    }

    [Fact]
    public void ShiftMovesTheCameraFourTimesAsFast()
    {
        Game game = _builder.Build("Meadow", false);
        Entity camera = Show(game, "Low");
        Vector3 start = game.Transforms.GetWorldPosition(camera);

        game.Engine.Input!.Events.Add(InputEvent.KeyDown(Key.D));
        LevelTestsBuilder.Run(game, 30);
        Vector3 slow = game.Transforms.GetWorldPosition(camera);
        game.Engine.Input.Events.Add(InputEvent.KeyDown(Key.ShiftLeft));
        LevelTestsBuilder.Run(game, 30);
        Vector3 fast = game.Transforms.GetWorldPosition(camera);

        (slow - start).Length().Should().BeApproximately(1.5f, 0.1f, "3 m a second");
        (fast - slow).Length().Should().BeApproximately(6, 0.3f);
    }

    [Theory]
    [InlineData(Key.E, 1.5f)]
    [InlineData(Key.Q, -1.5f)]
    public void EAndQMoveTheCameraUpAndDown(Key key, float metres)
    {
        Game game = _builder.Build("Meadow", false);
        Entity camera = Show(game, "Low");
        Vector3 before = game.Transforms.GetWorldPosition(camera);

        game.Engine.Input!.Events.Add(InputEvent.KeyDown(key));
        LevelTestsBuilder.Run(game, 30);

        Vector3 moved = game.Transforms.GetWorldPosition(camera) - before;
        moved.Y.Should().BeApproximately(metres, 0.1f);
        new Vector2(moved.X, moved.Z).Length().Should().BeLessThan(0.001f);
    }

    [Fact]
    public void ACameraMovedStandsAsTheLevelHasItOnceAnotherIsShown()
    {
        Game game = _builder.Build("Meadow", false);
        Entity camera = Show(game, "Low");
        Transform before = game.Transforms.GetLocal(camera);
        Move(game, 100, 100);
        game.Engine.Input!.Events.Add(InputEvent.ButtonDown(MouseButton.Left));
        Move(game, 300, 160);
        game.Engine.Input.Events.Add(InputEvent.ButtonUp(MouseButton.Left));
        game.Engine.Input.Events.Add(InputEvent.Scrolled(3));
        Press(game, Key.D);
        Transform moved = game.Transforms.GetLocal(camera);

        Press(game, Key.C);
        LevelTestsBuilder.Run(game, 5);

        moved.Should().NotBe(before);
        game.Transforms.GetLocal(camera).Should().Be(before);
        game.Direction!.Cameras.GetZoom(camera).Should().Be(1);
    }

    private static Entity Show(Game game, string name)
    {
        LevelTestsBuilder.Run(game, 2);
        CameraDirector director = game.Modules.Get<CameraExtension>().Director!;
        for (int i = 0; i < 8 && game.Names.GetName(director.Live) != name; i++)
        {
            Press(game, Key.C);
            LevelTestsBuilder.Run(game, 3);
        }

        game.Names.GetName(director.Live).Should().Be(name);
        return director.Live;
    }

    private static void Move(Game game, float x, float y)
    {
        game.Engine.Input!.Events.Add(InputEvent.MouseMoved(x, y));
        LevelTestsBuilder.Run(game, 1);
    }

    private static Vector3 LookOf(Game game, Entity camera)
    {
        return Vector3.Transform(-Vector3.UnitZ, game.Transforms.GetWorldRotation(camera));
    }

    private static void Press(Game game, Key key)
    {
        game.Engine.Input!.Events.Add(InputEvent.KeyDown(key));
        LevelTestsBuilder.Run(game, 1);
        game.Engine.Input.Events.Add(InputEvent.KeyUp(key));
        LevelTestsBuilder.Run(game, 1);
    }
}
