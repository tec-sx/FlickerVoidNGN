using System;
using System.IO;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Graphics;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Rendering;
using Straylight.Engine.Graphics.Windowing;
using Straylight.Engine.Services.Common;
using Straylight.Engine.Services.Configuration;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Engine.Sound;
using Straylight.Framework.Audio;
using Straylight.Framework.Graphics.Views;

namespace Straylight.Framework;

/// <summary>
/// Every game's program: it makes the game from its setup and plays it in a window by the real clock, keeping the player's settings,
/// key bindings and saves in the player's own folder. The options in <see cref="Help"/> change that: a run with no window goes in steps
/// of 1/60 s with every job on one thread, so the same frames give the same run.
/// </summary>
public static class GameProgram
{
    private const string Help = """
        With no option the game plays in its window.
          --scene Name          starts in this scene: Scenes/Name.slscene, or the scene's content path
          --hour 18.5           starts at this hour of the day
          --mood File           lays this mood over all
          --set Name=Value      sets a CVar for this run, such as r.VSync=true; may be given again
          --watch               builds content as its files are saved and shows it while the game plays
          --saves Folder        keeps the saves there
          --seed N              the seed of the game's random numbers
          --frames N            ends after N frames
          --profile             tells at the end what each part of a frame cost
          --validation          turns the graphics device's checks on
          --headless            no window, nothing drawn, 600 frames unless --frames says
          --picture File.png    no window; draws the run and writes its last frame
          --width N             no window; draws N pixels across, 1920 for a picture
          --check               reads all the content instead of playing, and fails when anything in it is wrong
          --views               shows the game's views one at a time with their samples instead of playing: the debug page's Views window
                                lists them, tries them on other screens, sizes and languages, and tells what makes them look so
          --view Name           the same, from this one: Pages/Items, or Items; with --picture it writes the view alone
          --schemas Folder      writes what an IDE checks and completes the project's files by into .schemas in this folder,
                                instead of playing

        """;

    private const int HeadlessFrames = 600;
    private const int PictureWidth = 1920;

    /// <summary>The last frames of a run that ends in a picture, which are drawn: enough for the light and the smoothing over frames to settle.</summary>
    private const int PictureFrames = 60;

    /// <summary>The first frames of a run, which compile and load and are left out of what a frame costs: half of a shorter run's.</summary>
    private const int SettlingFrames = 60;
    private const int FramesPerStep = AudioFormat.SampleRate / 60;
    private const string PlayerSettings = "Player.slsettings";
    private const string PlayerBindings = "Player.slinput";

    private static readonly TimeSpan Step = TimeSpan.FromSeconds(1.0 / 60);

    /// <summary>Runs the game as the arguments say and disposes its setup; the program's exit code: 0, 1 when the run failed, 2 for arguments it can't read.</summary>
    public static int Run(string[] arguments, GameSetup setup)
    {
        CommandLine line = new CommandLine(arguments);
        try
        {
            if (line.Has("--help"))
            {
                Console.Write(Help + setup.Help);
                return 0;
            }

            return Run(line, setup);
        }
        catch (FormatException exception)
        {
            Console.Error.WriteLine(exception.Message);
            return 2;
        }
        catch (Exception exception) when (exception is GraphicsUnavailableException || exception is ResourceException)
        {
            Console.Error.WriteLine(exception.Message);
            return 1;
        }
        finally
        {
            setup.Dispose();
        }
    }

    private static int Run(CommandLine line, GameSetup setup)
    {
        string content = Path.Combine(AppContext.BaseDirectory, "Content");
        GameOptions options = new GameOptions();
        options.Arguments = line;
        setup.Configure(options, content);
        if (options.Name.Length == 0)
        {
            throw new FormatException("The game has no project file: its Config folder needs one, Name.slproject.");
        }

        bool checking = line.Has("--check");
        string? schemas = line.Read("--schemas");
        string? picture = line.Read("--picture");
        int width = ReadWidth(line, picture);
        bool playing = !checking && schemas is null;
        bool window = playing && !line.Has("--headless") && width == 0;
        if (schemas is null)
        {
            options.Engine.Log.Outputs = LogOutputs.ForProgram(options.Name);
        }

        options.Engine.Input = true;
        options.Engine.Sound = new SoundOptions();
        options.Engine.Sound.OpenDevice = window;
        options.Engine.RunSettings = line.ReadAll("--set");
        if (window || width > 0)
        {
            options.Engine.Graphics = new GraphicsOptions();
            options.Engine.Graphics.Device.Validation = line.Has("--validation");
        }

        ReadView(line, options);
        if (window)
        {
            PlayInWindow(options);
        }
        else
        {
            PlayInSteps(options, width);
        }

        ReadStart(line, options);
        if (!playing || (options.View is not null && line.Read("--scene") is null))
        {
            options.StartScene = null;
        }

        bool profiling = line.Has("--profile");
        float hour = line.ReadNumber("--hour", -1);
        string? unread = line.FindUnread();
        if (unread is not null)
        {
            throw new FormatException("There is no option '" + unread + "'; --help lists them.");
        }

        ContentWatch? watch = null;
        if (line.Has("--watch"))
        {
            watch = ContentWatch.Start(content);
        }

        using (watch)
        using (Game game = Game.Create(options))
        {
            if (checking)
            {
                long problems = ContentCheck.Run(game);
                Console.WriteLine("The content has " + problems + " problems.");
                return (int)Math.Min(problems, 1);
            }

            if (schemas is not null)
            {
                ProjectSchemas.Write(game, schemas);
                return 0;
            }

            if (hour >= 0)
            {
                game.Clock.Set(1, hour);
            }

            if (window)
            {
                TellUnclaimed(game);
            }

            FrameCosts? costs = null;
            if (profiling)
            {
                costs = StartProfile(game, options.FrameLimit);
            }

            long drawnFrom = 0;
            if (picture is not null && !profiling)
            {
                drawnFrom = options.FrameLimit - PictureFrames;
            }

            if (options.View is null)
            {
                setup.Begin(game);
            }

            Play(game, costs, drawnFrom);
            return Finish(game, setup, options, costs, picture);
        }
    }

    /// <summary>The width asked for of a run drawn off screen; 0 for one in a window or not drawn at all.</summary>
    private static int ReadWidth(CommandLine line, string? picture)
    {
        int otherwise = 0;
        if (picture is not null)
        {
            otherwise = PictureWidth;
        }

        return line.ReadInteger("--width", otherwise);
    }

    // The log's own thread writes the lines, so none costs a frame a system call.
    private static void PlayInWindow(GameOptions options)
    {
        options.Engine.Log.WriteBehind = true;
        options.Engine.Graphics!.Window = new WindowOptions();
        options.Engine.Graphics.Window.Title = options.Name;
        options.FrameLimit = 0;
        options.SavesFolder = UserFolder.Get(options.Name, "Saves");
        string folder = UserFolder.Get(options.Name, "Settings");
        options.Engine.Resources.Add(new FolderSource(folder));
        options.Engine.UserSettingsFile = PlayerSettings;
        options.UserBindingsFile = PlayerBindings;
    }

    private static void PlayInSteps(GameOptions options, int width)
    {
        options.Engine.ManualTime = true;
        options.Engine.Workers = 0;
        if (options.FrameLimit == 0)
        {
            options.FrameLimit = HeadlessFrames;
            if (options.View is not null)
            {
                options.FrameLimit = PictureFrames * 2;
            }
        }

        if (width > 0)
        {
            options.MainView = new RenderViewDescription(width, width * 9 / 16, RenderLayers.World);
            options.MainView.Srgb = true;
        }
    }

    private static void ReadStart(CommandLine line, GameOptions options)
    {
        string? scene = line.Read("--scene");
        if (scene is not null)
        {
            options.StartScene = scene;
            if (!Path.HasExtension(scene))
            {
                options.StartScene = "Scenes/" + scene + ".slscene";
            }
        }

        string? mood = line.Read("--mood");
        if (mood is not null)
        {
            options.Mood = mood;
        }

        string? saves = line.Read("--saves");
        if (saves is not null)
        {
            options.SavesFolder = saves;
        }

        options.FrameLimit = line.ReadInteger("--frames", options.FrameLimit);
        options.Seed = (ulong)line.ReadInteger("--seed", (int)options.Seed);
    }

    private static void ReadView(CommandLine line, GameOptions options)
    {
        if (line.Has("--views"))
        {
            options.View = string.Empty;
        }

        string? view = line.Read("--view");
        if (view is not null)
        {
            options.View = view;
        }
    }

    // In a window every part is made that declares CVars, so a name that is left is a mistake.
    private static void TellUnclaimed(Game game)
    {
        string[] names = game.Engine.Configuration.GetUnclaimed();
        LogCategory log = game.Engine.Log.Category("Configuration");
        for (int i = 0; i < names.Length; i++)
        {
            log.Write(LogLevel.Warning, "The settings name " + names[i] + ", which is no CVar of this game.");
        }
    }

    private static FrameCosts StartProfile(Game game, int frames)
    {
        int settling = SettlingFrames;
        if (frames > 0)
        {
            settling = Math.Min(settling, frames / 2);
        }

        if (game.Graphics is not null)
        {
            game.Graphics.MainView.Renderer.Profiling = true;
        }

        return new FrameCosts(settling);
    }

    private static void Play(Game game, FrameCosts? costs, long drawnFrom)
    {
        // With no device to play on, the program mixes the sound itself, as the device's thread would ask for it.
        SoundManager? sound = game.Engine.Sound;
        bool mixing = sound is not null && !sound.IsPulled;
        float[] mixed = new float[FramesPerStep * AudioFormat.Channels];
        bool stepping = game.Engine.Time.IsManual;
        long frame = 0;
        while (true)
        {
            if (stepping)
            {
                game.Engine.Time.Advance(Step);
            }

            if (drawnFrom > 0)
            {
                game.Graphics!.MainView.Enabled = frame >= drawnFrom;
            }

            if (!game.RunFrame())
            {
                return;
            }

            if (mixing)
            {
                sound!.Render(mixed);
            }

            if (costs is not null)
            {
                costs.Add(game.Frame.Profile);
            }

            frame++;
        }
    }

    private static int Finish(Game game, GameSetup setup, GameOptions options, FrameCosts? costs, string? picture)
    {
        int code = 0;
        if (options.View is null)
        {
            code = setup.Finish(game);
        }

        if (costs is not null)
        {
            RenderProfile? renderer = null;
            if (game.Graphics is not null)
            {
                renderer = game.Graphics.MainView.Renderer.Profile;
                Console.WriteLine("Graphics: " + game.Graphics.Statistics);
            }

            costs.Print(renderer);
        }

        if (picture is not null)
        {
            PictureFile.Write(game.Engine.Graphics!.Device, game.Graphics!.MainView.Target!, picture);
        }

        // What a run was given for itself alone is not the player's to keep.
        if (options.Engine.UserSettingsFile is not null && options.Engine.RunSettings.Length == 0 && options.View is null)
        {
            KeepPlayerSettings(game.Engine.Configuration, game.Engine.Resources);
        }

        return code;
    }

    private static void KeepPlayerSettings(ConfigurationManager configuration, ResourceManager resources)
    {
        string? json = configuration.WritePlayer();
        if (json is not null)
        {
            resources.WriteText(PlayerSettings, json);
        }
        else if (resources.Exists(PlayerSettings))
        {
            resources.Delete(PlayerSettings);
        }
    }
}
