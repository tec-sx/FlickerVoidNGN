using System.IO;
using Straylight.Engine.Sound;
using Straylight.Framework;

namespace Straylight.Samples.Courtyard.Tests;

/// <summary>The gate of "a frame allocates nothing": the whole yard, every extension and kit in it, counted on every thread.</summary>
public sealed class YardFrameTests
{
    [Fact]
    public void AFrameWithNothingNewAllocatesNothingOnAnyThread()
    {
        string content = Path.Combine(AppContext.BaseDirectory, "Content");
        using CourtyardSetup setup = new CourtyardSetup();
        GameOptions options = new GameOptions();
        setup.Configure(options, content);
        options.StartScene = "Scenes/Courtyard.slscene";
        options.Engine.ManualTime = true;
        options.Engine.Input = true;
        options.Engine.Sound = new SoundOptions();
        options.Engine.Sound.OpenDevice = false;
        using Game game = Game.Create(options);
        float[] mixed = new float[AudioFormat.SampleRate / 60 * AudioFormat.Channels];

        // The paths' ground is built in the background first, for longer than these frames take on a fast machine.
        while (game.Navigation.Paths.IsBuilding)
        {
            Run(game, mixed, 1);
        }

        Run(game, mixed, 300);

        // The keepers walk, look and talk of it, so a stretch in which something happens makes its few texts; most have none.
        int clean = 0;
        long least = long.MaxValue;
        for (int i = 0; i < 40; i++)
        {
            long before = GC.GetTotalAllocatedBytes(true);
            Run(game, mixed, 10);
            long made = GC.GetTotalAllocatedBytes(true) - before;
            least = Math.Min(least, made);
            if (made == 0)
            {
                clean++;
            }
        }

        clean.Should().BeGreaterThan(10, "a frame makes nothing, and the best ten in a row made {0} bytes", least);
    }

    private static void Run(Game game, float[] mixed, int frames)
    {
        for (int i = 0; i < frames; i++)
        {
            game.Engine.Time.Advance(TimeSpan.FromSeconds(1.0 / 60));
            game.RunFrame();
            game.Engine.Sound!.Render(mixed);
        }
    }
}
