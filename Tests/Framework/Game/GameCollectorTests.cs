using Straylight.Framework.Rules;

namespace Straylight.Framework.Tests;

[CollectionDefinition(nameof(GameCollectorTests), DisableParallelization = true)]
public sealed class GameCollectorTestsCollection
{
}

/// <summary>Holding the collector off holds it off for the whole test program, so these run alone.</summary>
[Collection(nameof(GameCollectorTests))]
public class GameCollectorTests
{
    private const float Frame = 0.02f;

    [Fact]
    public void InAWindowTheCollectorIsHeldOnceASceneIsLoadedAndRunsAsTheGameIsPaused()
    {
        using Game game = new GameTestsBuilder().InWindow().WithStartScene().Build();
        Tag menu = game.Tags.Declare("Pause.Menu");
        GameTestsBuilder.Step(game, Frame);
        GameTestsBuilder.Step(game, Frame);
        GameTestsBuilder.Step(game, Frame);
        bool held = game.Engine.Memory.IsCollectorHeld;
        int before = GC.CollectionCount(2);

        GameTestsBuilder.Step(game, Frame);
        int playing = GC.CollectionCount(2);
        game.Pauses.Set(menu, true);
        GameTestsBuilder.Step(game, Frame);
        int paused = GC.CollectionCount(2);
        GameTestsBuilder.Step(game, Frame);
        int waiting = GC.CollectionCount(2);
        game.Pauses.Set(menu, false);
        GameTestsBuilder.Step(game, Frame);
        bool heldOn = game.Engine.Memory.IsCollectorHeld;
        int after = GC.CollectionCount(2);
        game.Stop();

        held.Should().BeTrue();
        playing.Should().Be(before);
        paused.Should().BeGreaterThan(before);
        waiting.Should().Be(paused);
        after.Should().Be(paused);
        heldOn.Should().BeTrue();
        game.Engine.Memory.IsCollectorHeld.Should().BeFalse("a game that is stopped lets the collector run");
    }

    [Fact]
    public void WithNoWindowTheCollectorIsLeftToTheProgram()
    {
        using Game game = new GameTestsBuilder().WithStartScene().Build();

        for (int i = 0; i < 4; i++)
        {
            GameTestsBuilder.Step(game, Frame);
        }

        game.Engine.Memory.IsCollectorHeld.Should().BeFalse();
    }
}
