using System.IO;
using Straylight.Engine.Graphics;
using Straylight.Engine.Graphics.Textures;
using Straylight.Framework;
using Straylight.Framework.Rules;

namespace Straylight.Samples.Showcase.Tests;

/// <summary>What every level of the showcase holds to: nothing in it is wrong, there is something to see, and a frame allocates nothing.</summary>
public sealed class LevelTests : IDisposable
{
    private readonly LevelTestsBuilder _builder = new LevelTestsBuilder();

    public static TheoryData<string> Levels
    {
        get
        {
            TheoryData<string> levels = new TheoryData<string>();
            foreach (string level in ShowcaseGame.Levels)
            {
                levels.Add(level);
            }

            return levels;
        }
    }

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Theory]
    [MemberData(nameof(Levels))]
    public void ALevelLoadsWithNothingToTell(string level)
    {
        Game game = _builder.Build(level, false);

        LevelTestsBuilder.Run(game, 3);

        game.Scenes.Main!.Path.Should().Be(ShowcaseGame.GetPath(level));
        _builder.Told.Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(Levels))]
    public void ALevelDrawsAPicture(string level)
    {
        Game game = _builder.Build(level, true);
        LevelTestsBuilder.Run(game, 4);
        string file = Path.Combine(Path.GetTempPath(), "showcase-" + level + "-" + Guid.NewGuid() + ".png");

        PictureFile.Write(game.Engine.Graphics!.Device, game.Graphics!.MainView.Target!, file);

        // A PNG of one colour is some hundred bytes at this size.
        long bytes = new FileInfo(file).Length;
        File.Delete(file);
        bytes.Should().BeGreaterThan(20000);
    }

    [Theory]
    [MemberData(nameof(Levels))]
    public void ALevelRunsWithoutAllocating(string level)
    {
        Game game = _builder.Build(level, false);
        LevelTestsBuilder.RunUntilSettled(game);

        long made = Straylight.Tests.Allocations.Least(() => LevelTestsBuilder.Run(game, 60));

        made.Should().Be(0);
    }

    /// <summary>Goes through all the levels ten times: the last round leaves what the first did.</summary>
    [Fact]
    public void ALevelLeavesNothingBehind()
    {
        const int Rounds = 10;
        ReadOnlySpan<string> levels = ShowcaseGame.Levels;
        Game game = _builder.Build(levels[0], false);
        LevelTestsBuilder.RunUntilSettled(game);
        string first = string.Empty;
        for (int visit = 1; visit <= Rounds * levels.Length; visit++)
        {
            string path = ShowcaseGame.GetPath(levels[visit % levels.Length]);
            game.Scenes.Travel(path, Tag.None);
            _builder.RunUntil(game, path);
            LevelTestsBuilder.Run(game, 5);
            if (visit == levels.Length)
            {
                LevelTestsBuilder.RunUntilSettled(game);
                first = LevelTestsBuilder.Count(game);
            }
        }

        LevelTestsBuilder.RunUntilSettled(game);

        LevelTestsBuilder.Count(game).Should().Be(first);
        _builder.Told.Should().BeEmpty();
    }

    /// <summary>
    /// Goes between a level of ground, plants and water, one of rooms and one of painted layers, decals and a sign on a wall, drawn: each
    /// round leaves on the GPU what the first did.
    /// </summary>
    [Fact]
    public void ALevelThatWasDrawnLeavesNothingOnTheGpu()
    {
        const int Rounds = 3;
        string[] levels = new string[] { "House", "Alley", "River" };
        Game game = _builder.Build(levels[^1], true);
        LevelTestsBuilder.Run(game, 5);
        string[] left = new string[Rounds];
        for (int round = 0; round < Rounds; round++)
        {
            foreach (string level in levels)
            {
                string path = ShowcaseGame.GetPath(level);
                game.Scenes.Travel(path, Tag.None);
                _builder.RunUntil(game, path);
                LevelTestsBuilder.Run(game, 5);
            }

            left[round] = LevelTestsBuilder.CountOnGpu(game);
        }

        left.Should().AllBe(left[0]);
        _builder.Told.Should().BeEmpty();
    }

    [Fact]
    public void EachLevelHasACameraToStartWith()
    {
        foreach (string level in ShowcaseGame.Levels)
        {
            string path = Path.Combine(AppContext.BaseDirectory, "Content", ShowcaseGame.GetPath(level));

            File.ReadAllText(path).Should().Contain("startCamera", level);
        }
    }
}
