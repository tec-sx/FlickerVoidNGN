using System;
using System.Globalization;
using System.IO;
using Straylight.Engine.Graphics;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Rendering;
using Straylight.Engine.Graphics.Windowing;
using Straylight.Engine.Services.Configuration;
using Straylight.Engine.Services.Logging;
using Straylight.Extensions.Camera;
using Straylight.Extensions.Camera.Transitions;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Views;

namespace Straylight.Samples.Showcase;

/// <summary>
/// Eleven levels made of scene files alone, to be looked at, changed in the editor and measured: a valley, a river, a wood through the
/// seasons, a meadow, a lake, a sunset by the sea, a canal at night, a pool, a street, a house of three storeys beside the same one
/// cut open, and a tavern by the light of its candles. <c>--window</c> shows them, going from one to the next as
/// <see cref="LevelSystem"/> says; with no window it plays 60 frames of the first level and draws nothing.
/// <c>--scene Wood</c> names the level, <c>--camera Low</c> one of its cameras and <c>--hour 15</c> the hour. <c>--picture wood.png</c>
/// draws it off screen, <c>--width 960</c> across (1920 when not given, at 16 to 9), and writes the last frame; <c>--edges Msaa4x</c> says how edges are smoothed (Off, Cmaa2,
/// Msaa4x, Dlaa or DlssQuality), <c>--frames N</c> plays
/// N frames, <c>--profile</c> tells what each part of the frame costs, <c>--validation</c> turns the graphics device's checks on, and
/// <c>--check</c> reads all the content and fails when anything in it is wrong.
/// </summary>
public static class Program
{
    private const int Frames = 60;
    private const int DefaultWidth = 1920;

    /// <summary>The frames the renderer's costs are averaged over: a third of those played, so the last ones are past the loading.</summary>
    private const int ProfiledFrames = 20;

    public static int Main(string[] args)
    {
        string content = Path.Combine(AppContext.BaseDirectory, "Content");
        using ShowcaseSetup setup = new ShowcaseSetup();
        GameOptions options = new GameOptions();
        setup.Configure(options, content);
        options.Engine.Log.Outputs = LogOutputs.ForProgram("Showcase");
        bool window = HasSwitch(args, "--window");
        bool profiling = HasSwitch(args, "--profile");
        bool checking = HasSwitch(args, "--check");
        string? picture = ReadText(args, "--picture");
        options.Engine.ManualTime = !window;
        options.Engine.Input = window || checking;
        options.FrameLimit = Frames;
        if (window)
        {
            options.FrameLimit = 0;
        }

        if (window || profiling || picture is not null)
        {
            options.Engine.Graphics = new GraphicsOptions();
            options.Engine.Graphics.Device.Validation = HasSwitch(args, "--validation");
            options.Engine.Graphics.VSync = HasSwitch(args, "--vsync");
        }

        if (window)
        {
            options.Engine.Log.WriteBehind = true;
            options.Engine.Graphics!.Window = new WindowOptions();
            options.Engine.Graphics.Window.Title = "Straylight: showcase";
        }
        else
        {
            int width = (int)ReadNumber(args, "--width", DefaultWidth);
            options.MainView = new RenderViewDescription(width, width * 9 / 16, RenderLayers.World);
            options.MainView.Srgb = true;
        }

        options = GameOptions.FromArguments(args, options);
        string level = LevelsModule.Levels[0];
        string? named = ReadText(args, "--scene");
        if (named is not null)
        {
            level = named;
        }

        options.StartScene = LevelsModule.GetPath(level);
        if (checking)
        {
            options.StartScene = null;
        }

        Game game;
        try
        {
            game = Game.Create(options);
        }
        catch (GraphicsUnavailableException exception)
        {
            Console.Error.WriteLine(exception.Message);
            return 1;
        }

        using (game)
        {
            if (checking)
            {
                long problems = ContentCheck.Run(game);
                Console.WriteLine("The content has " + problems + " problems.");
                return (int)Math.Min(problems, 1);
            }

            if (game.Graphics is not null)
            {
                Renderer renderer = game.Graphics.MainView.Renderer;
                renderer.Sky = true;
                renderer.Profiling = profiling;
                renderer.Profile.Window = ProfiledFrames;
            }

            string? edges = ReadText(args, "--edges");
            ConfigVariable? antiAliasing = game.Engine.Configuration.FindVariable("r.AntiAliasing");
            if (edges is not null && antiAliasing is not null && !antiAliasing.TrySet(edges))
            {
                Console.Error.WriteLine(antiAliasing.DescribeInvalid(edges));
                return 1;
            }

            if (edges is not null && antiAliasing is not null && game.Graphics is not null)
            {
                game.Graphics.MainView.Renderer.AntiAliasing = (AntiAliasing)antiAliasing.Integer;
            }

            float hour = ReadNumber(args, "--hour", -1);
            if (hour >= 0)
            {
                game.Clock.Set(1, hour);
            }

            FrameCosts costs = new FrameCosts();
            string? camera = ReadText(args, "--camera");
            Play(game, camera, costs);
            if (profiling && game.Graphics is not null)
            {
                costs.Print(game.Graphics.MainView.Renderer.Profile);
            }

            if (picture is not null && game.Graphics is not null && game.Graphics.MainView.Target is not null)
            {
                PictureFile.Write(game.Engine.Graphics!.Device, game.Graphics.MainView.Target, picture);
            }
        }

        return 0;
    }

    private static void Play(Game game, string? camera, FrameCosts costs)
    {
        TimeSpan step = TimeSpan.FromSeconds(1.0 / 60);
        while (true)
        {
            if (game.Engine.Time.IsManual)
            {
                game.Engine.Time.Advance(step);
            }

            if (!game.RunFrame())
            {
                return;
            }

            costs.Add(game.Frame.Profile);
            if (camera is not null)
            {
                Show(game, camera);
                camera = null;
            }
        }
    }

    private static void Show(Game game, string camera)
    {
        CameraDirector? director = game.Modules.Get<CameraExtension>().Director;
        if (director is null || game.Direction is null)
        {
            return;
        }

        ReadOnlySpan<Entity> cameras = game.Direction.Cameras.Entities;
        for (int i = 0; i < cameras.Length; i++)
        {
            if (game.Names.GetName(cameras[i]) == camera)
            {
                CameraTransition cut = CameraTransition.Cut();
                director.Switch(cameras[i], in cut);
                return;
            }
        }

        Console.Error.WriteLine("The level has no camera called " + camera + ".");
    }

    private static bool HasSwitch(string[] args, string name)
    {
        return Array.IndexOf(args, name) >= 0;
    }

    private static string? ReadText(string[] args, string name)
    {
        int at = Array.IndexOf(args, name);
        if (at < 0 || at + 1 >= args.Length)
        {
            return null;
        }

        return args[at + 1];
    }

    private static float ReadNumber(string[] args, string name, float otherwise)
    {
        string? text = ReadText(args, name);
        if (text is null)
        {
            return otherwise;
        }

        return float.Parse(text, CultureInfo.InvariantCulture);
    }
}
