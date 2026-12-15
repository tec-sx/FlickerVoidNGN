using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Flow;
using Straylight.Framework.Gameplay.Animation.Skeletons;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;

namespace Straylight.Samples.Courtyard;

/// <summary>
/// The first program on the Straylight Framework, with no window: a game with one small kit loads a courtyard, plays it in steps of
/// 1/60 s and prints what its keepers decide and do. A bell rings after four seconds and they gather and bow; the game is saved
/// at five seconds and laid back at seven. The keepers' rig and clips are made in memory before the game starts
/// (<see cref="KeeperBody"/>). <c>--frames N</c> plays N frames (600 when not given), <c>--seed N</c> changes their walks.
/// </summary>
public static class Program
{
    private const int SaveFrame = 300;
    private const int LoadFrame = 420;

    public static int Main(string[] args)
    {
        string content = Path.Combine(AppContext.BaseDirectory, "Content");
        using FolderSource files = new FolderSource(content);
        MemoryFileSource made = new MemoryFileSource("made", false);
        Skeleton keeper = KeeperBody.ReadSkeleton(content);
        KeeperBody.Add(keeper, made);
        GameOptions defaults = new GameOptions();
        defaults.Engine.ManualTime = true;
        defaults.Engine.Workers = 0;
        defaults.Engine.Log.Outputs = new ILogOutput[] { new ConsoleLogOutput() };
        defaults.Engine.Resources.Sources = new IFileSource[] { files, made };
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
            Entity walker = walkers[i];
            Vector3 place = game.Transforms.GetWorldPosition(walker);
            string at = place.X.ToString("0.00", CultureInfo.InvariantCulture) + ", " + place.Z.ToString("0.00", CultureInfo.InvariantCulture);
            string state = game.Tags.GetName(game.Behaviour.GetState(walker));
            string body = game.Animation.Animators.GetState(walker, ReportSystem.BodyMachine);
            int steps = kit.Report.GetSteps(walker);
            Vector3 head;
            Quaternion facing;
            game.Animation.Animators.TryGetJoint(walker, "head", out head, out facing);
            string height = head.Y.ToString("0.00", CultureInfo.InvariantCulture);
            Console.WriteLine("  " + game.Names.GetName(walker).PadRight(5) + " at " + at + " in " + state + ", " + body + ", " + steps + " steps, head at " + height + " m");
        }

        Tag bows = game.Tags.Get("Keeper.Bows");
        Console.WriteLine("Bows counted by the timeline's effect: " + game.Facts.GetInt(bows));

        FrameProfile profile = game.Frame.Profile;
        Console.WriteLine("The last frame, in microseconds:");
        for (int i = 0; i < profile.Count; i++)
        {
            double microseconds = profile.GetMilliseconds(i) * 1000;
            Console.WriteLine("  " + profile.GetName(i).PadRight(12) + microseconds.ToString("0.0", CultureInfo.InvariantCulture));
        }
    }
}
