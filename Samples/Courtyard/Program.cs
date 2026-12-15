using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Flow;
using Straylight.Framework.Saves;

namespace Straylight.Samples.Courtyard;

/// <summary>
/// The first program on the Straylight Framework, with no window: a game with one small kit loads a courtyard, plays it in steps of
/// 1/60 s and prints what its keepers decide. A bell rings after four seconds and they gather; the game is saved at five seconds
/// and laid back at seven. <c>--frames N</c> plays N frames (600 when not given), <c>--seed N</c> changes their walks.
/// </summary>
public static class Program
{
    private const int SaveFrame = 300;
    private const int LoadFrame = 420;

    public static int Main(string[] args)
    {
        string content = Path.Combine(AppContext.BaseDirectory, "Content");
        using FolderSource files = new FolderSource(content);
        GameOptions defaults = new GameOptions();
        defaults.Engine.ManualTime = true;
        defaults.Engine.Workers = 0;
        defaults.Engine.Log.Outputs = new ILogOutput[] { new ConsoleLogOutput() };
        defaults.Engine.Resources.Sources = new IFileSource[] { files };
        defaults.TagsFile = "Tags.fvtags";
        defaults.StartScene = "Scenes/Courtyard.fvscene";
        defaults.Kits = new Kit[] { new CourtyardKit() };
        defaults.FrameLimit = 600;
        defaults.Seed = 1;
        GameOptions options = GameOptions.FromArguments(args, defaults);

        using Game game = Game.Create(options);
        FlowGraph bell = game.Flow.Load("Flows/Bell.fvflow");
        game.Flow.Start(bell, game.Flow.CreateContext(Entity.None, Entity.None));
        TimeSpan step = TimeSpan.FromSeconds(1.0 / 60);
        int frame = 0;
        while (true)
        {
            game.Engine.Time.Advance(step);
            if (!game.RunFrame())
            {
                break;
            }

            frame++;
            if (frame == SaveFrame)
            {
                game.Saves.Write("Courtyard", SaveKindType.Manual);
                Console.WriteLine("  saving");
            }
            else if (frame == LoadFrame)
            {
                string problem;
                if (!game.Saves.Load("Courtyard", out problem))
                {
                    Console.Error.WriteLine(problem);
                    return 1;
                }

                Console.WriteLine("  loading the save");
            }
        }

        PrintEnd(game, frame);
        return 0;
    }

    private static void PrintEnd(Game game, int frames)
    {
        CourtyardKit kit = game.Kits.Get<CourtyardKit>();
        Console.WriteLine();
        Console.WriteLine(frames + " frames played.");
        ReadOnlySpan<Entity> walkers = kit.Walkers.Entities;
        for (int i = 0; i < walkers.Length; i++)
        {
            Vector3 place = game.Transforms.GetWorldPosition(walkers[i]);
            string at = place.X.ToString("0.00", CultureInfo.InvariantCulture) + ", " + place.Z.ToString("0.00", CultureInfo.InvariantCulture);
            string state = game.Tags.GetName(game.Behaviour.GetState(walkers[i]));
            Console.WriteLine("  " + game.Names.GetName(walkers[i]).PadRight(5) + " at " + at + " in " + state);
        }

        FrameProfile profile = game.Frame.Profile;
        Console.WriteLine("The last frame, in microseconds:");
        for (int i = 0; i < profile.Count; i++)
        {
            double microseconds = profile.GetMilliseconds(i) * 1000;
            Console.WriteLine("  " + profile.GetName(i).PadRight(12) + microseconds.ToString("0.0", CultureInfo.InvariantCulture));
        }
    }
}
