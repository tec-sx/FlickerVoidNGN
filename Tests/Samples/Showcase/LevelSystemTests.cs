using System.Numerics;
using Straylight.Engine.Input;
using Straylight.Extensions.Camera;
using Straylight.Framework;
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

    private static void Press(Game game, Key key)
    {
        game.Engine.Input!.Events.Add(InputEvent.KeyDown(key));
        LevelTestsBuilder.Run(game, 1);
        game.Engine.Input.Events.Add(InputEvent.KeyUp(key));
        LevelTestsBuilder.Run(game, 1);
    }
}
