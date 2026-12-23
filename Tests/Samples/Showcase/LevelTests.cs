using System.IO;
using Straylight.Engine.Graphics;
using Straylight.Engine.Graphics.Textures;
using Straylight.Framework;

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
            foreach (string level in LevelsModule.Levels)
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

        game.Scenes.Main!.Path.Should().Be(LevelsModule.GetPath(level));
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

    [Fact]
    public void EachLevelHasACameraToStartWith()
    {
        foreach (string level in LevelsModule.Levels)
        {
            string path = Path.Combine(AppContext.BaseDirectory, "Content", LevelsModule.GetPath(level));

            File.ReadAllText(path).Should().Contain("startCamera", level);
        }
    }
}
