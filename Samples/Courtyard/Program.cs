using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using Straylight.Engine.Graphics;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Rendering;
using Straylight.Engine.Graphics.Windowing;
using Straylight.Engine.Input;
using Straylight.Engine.Services.Common;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Engine.Sound;
using Straylight.Extensions.Atmosphere;
using Straylight.Extensions.Camera;
using Straylight.Extensions.Character;
using Straylight.Extensions.Character.Feet;
using Straylight.Extensions.Debug;
using Straylight.Extensions.Music;
using Straylight.Extensions.Music.Playing;
using Straylight.Framework;
using Straylight.Framework.Animation.Skeletons;
using Straylight.Framework.Audio;
using Straylight.Framework.Direction;
using Straylight.Framework.Direction.Sequences;
using Straylight.Framework.Entities;
using Straylight.Framework.Flow;
using Straylight.Framework.Graphics.Views;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;
using Straylight.Framework.UI;
using Straylight.Framework.UI.Markers;
using Straylight.Framework.UI.Stages;
using Straylight.Samples.Showcase;

namespace Straylight.Samples.Courtyard;

/// <summary>
/// The first program on the Straylight Framework: a game on every kit, the extensions but Terrain, Water, Foliage and Architect, and one small kit of its own loads a courtyard,
/// plays it in steps of 1/60 s (with a window, by the real clock until the window closes) and prints what its keepers decide and do; the keepers are characters, their feet stood on the yard's
/// ground. A bell rings after four seconds and they gather and bow; the game is
/// saved at five seconds and laid back at seven. The keepers' rig, clips and models are made in memory before the game starts
/// (<see cref="KeeperBody"/>, <see cref="CourtyardLooks"/>). It is seen through the scene's camera, held on a boom from above at an
/// angle and swung slowly by a sequence, shaken as the bell rings, in the evening's light laid as a mood. With no option at all it
/// opens its window and is heard. With no window it draws nothing; <c>--window</c> draws the courtyard in one, and <c>--validation</c> turns the graphics device's checks on. It is heard
/// from the middle of the yard, turned as the camera looks: the bell, the keepers' bows, the lantern's hum, the wind and the birds
/// of the evening; with no device the program mixes the sound itself, and <c>--sound</c> plays it on the machine's.
/// It reads the player's hand through the input map <c>Input/Courtyard.slinput</c>: a click tells what is under the pointer and F10
/// ends the game (Escape and Tab open the Interface kit's hub); with no window the program clicks on a keeper itself at 4.5 seconds,
/// and with <c>--drive</c> on the car instead, which the player then drives and leaves or with <c>--carry</c> on a crate, which the player takes, puts down, takes again and throws
/// (nothing is saved and laid back in those runs). <c>--frames N</c> plays N frames (600 when not given with no window, no end with one; 0 for no end), <c>--seed N</c> changes their walks,
/// <c>--press 0x3,Enter,Tab</c> clicks on who has that id and presses those keys, one every half second (<see cref="PressingHand"/>), <c>--picture yard.png</c> draws the run off screen (<c>--width 1920</c>) and
/// writes its last frame, <c>--watch</c> plays the night watch instead (<see cref="WatchRun"/>), and <c>--check</c> reads all the content instead of playing and fails when anything in it is wrong.
/// </summary>
public static class Program
{
    private const int SaveFrame = 300;
    private const int LoadFrame = 420;
    private const int PointFrame = 270;
    private const int DriveFrames = 1200;
    private const float ClickHeight = 0.3f;
    private static readonly TimeSpan SaveTime = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan LoadTime = TimeSpan.FromSeconds(7);
    private const int DefaultWidth = 1920;

    /// <summary>The frames drawn of a run that ends in a picture: enough for the smoothing over frames to settle.</summary>
    private const int DrawnFrames = 10;
    private const int FramesPerStep = AudioFormat.SampleRate / 60;

    public static int Main(string[] args)
    {
        string content = Path.Combine(AppContext.BaseDirectory, "Content");
        using CourtyardSetup setup = new CourtyardSetup();
        setup.ShowsDebugPage = HasSwitch(args, "--debug");
        GameOptions defaults = new GameOptions();
        setup.Configure(defaults, content);
        defaults.Engine.Log.Outputs = LogOutputs.ForProgram("Courtyard");
        defaults.StartScene = "Scenes/Courtyard.slscene";
        bool window = args.Length == 0 || HasSwitch(args, "--window");
        defaults.Engine.ManualTime = !window;
        if (window)
        {
            defaults.SavesFolder = UserFolder.Get("Courtyard", "Saves");
        }

        // In a window the log's own thread writes the lines, so none costs a frame a system call.
        defaults.Engine.Log.WriteBehind = window;

        // With no window the run is the gate's: every job on this thread, so the same frames give the same lines.
        if (!window)
        {
            defaults.Engine.Workers = 0;
        }

        bool stress = HasSwitch(args, "--stress");
        if (stress)
        {
            StressCounts counts = StressCounts.FromArguments(args);
            MemoryFileSource stressFiles = MakeStressYard(content, counts);
            IFileSource[] sources = defaults.Engine.Resources.Sources;
            IFileSource[] withStress = new IFileSource[sources.Length + 1];
            Array.Copy(sources, withStress, sources.Length);
            withStress[sources.Length] = stressFiles;
            defaults.Engine.Resources.Sources = withStress;
            defaults.StartScene = StressScene.ScenePath;
            ReportSystem.Quiet = true;
            Console.WriteLine("Stress yard: " + counts.ToString());
        }

        bool watching = HasSwitch(args, "--watch");
        if (watching)
        {
            defaults.StartScene = WatchRun.ScenePath;
        }

        string? scene = ReadText(args, "--scene");
        if (scene is not null)
        {
            defaults.StartScene = scene;
        }

        string? mood = ReadText(args, "--mood");
        if (mood is not null)
        {
            defaults.Mood = mood;
        }

        string? writeTo = ReadText(args, "--write-stress");
        if (writeTo is not null)
        {
            StressCounts counts = StressCounts.FromArguments(args);
            WriteStressYard(content, writeTo, counts);
            return 0;
        }
        defaults.FrameLimit = 600;
        if (HasSwitch(args, "--drive") || HasSwitch(args, "--carry"))
        {
            defaults.FrameLimit = DriveFrames;
        }
        defaults.Engine.Input = true;
        defaults.Engine.Sound = new SoundOptions();
        defaults.Engine.Sound.OpenDevice = args.Length == 0 || HasSwitch(args, "--sound");
        if (window)
        {
            defaults.FrameLimit = 0;
            defaults.Engine.Graphics = new GraphicsOptions();
            defaults.Engine.Graphics.Window = new WindowOptions();
            defaults.Engine.Graphics.Window.Title = "Straylight: courtyard";
            defaults.Engine.Graphics.Device.Validation = HasSwitch(args, "--validation");
            defaults.Engine.Graphics.VSync = HasSwitch(args, "--vsync");
        }

        string? picture = ReadText(args, "--picture");
        if (picture is not null)
        {
            defaults.Engine.Graphics = new GraphicsOptions();
            string? given = ReadText(args, "--width");
            int width = DefaultWidth;
            if (given is not null)
            {
                width = int.Parse(given, CultureInfo.InvariantCulture);
            }

            defaults.MainView = new RenderViewDescription(width, width * 9 / 16, RenderLayers.World);
            defaults.MainView.Srgb = true;
        }

        GameOptions options = GameOptions.FromArguments(args, defaults);
        bool checking = HasSwitch(args, "--check");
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

        if (checking)
        {
            long problems = ContentCheck.Run(game);
            game.Dispose();
            Console.WriteLine("The content has " + problems + " problems.");
            return (int)Math.Min(problems, 1);
        }

        bool profiling = HasSwitch(args, "--profile");
        if (profiling && game.Graphics is not null)
        {
            game.Graphics.MainView.Renderer.Profiling = true;
        }

        int result;
        if (watching)
        {
            result = WatchRun.Play(game);
        }
        else
        {
            bool driving = HasSwitch(args, "--drive");
            bool carrying = HasSwitch(args, "--carry");
            PressingHand? presser = null;
            string? presses = ReadText(args, "--press");
            if (presses is not null)
            {
                presser = new PressingHand(game, presses);
            }

            long drawnFrom = 0;
            if (picture is not null)
            {
                drawnFrom = options.FrameLimit - DrawnFrames;
            }

            result = Play(game, stress, profiling, driving, carrying, presser, drawnFrom);
        }

        if (picture is not null && game.Graphics is not null && game.Graphics.MainView.Target is not null)
        {
            PictureFile.Write(game.Engine.Graphics!.Device, game.Graphics.MainView.Target, picture);
        }

        game.Dispose();
        return result;
    }

    private static MemoryFileSource MakeStressYard(string content, StressCounts counts)
    {
        string courtyard = File.ReadAllText(Path.Combine(content, "Scenes", "Courtyard.slscene"));
        string yard = File.ReadAllText(Path.Combine(content, "Environments", "Yard.slenv"));
        string scene = StressScene.MakeScene(courtyard, counts);
        string environment = StressScene.MakeEnvironment(yard);
        MemoryFileSource files = new MemoryFileSource("stress", false);
        byte[] sceneBytes = System.Text.Encoding.UTF8.GetBytes(scene);
        byte[] environmentBytes = System.Text.Encoding.UTF8.GetBytes(environment);
        files.Add(StressScene.ScenePath, sceneBytes);
        files.Add(StressScene.EnvironmentPath, environmentBytes);
        return files;
    }

    // Writes the stress yard's scene and day into a content folder, such as the sample's own, for the editor to open.
    private static void WriteStressYard(string content, string folder, StressCounts counts)
    {
        string courtyard = File.ReadAllText(Path.Combine(content, "Scenes", "Courtyard.slscene"));
        string yard = File.ReadAllText(Path.Combine(content, "Environments", "Yard.slenv"));
        string scene = StressScene.MakeScene(courtyard, counts);
        string environment = StressScene.MakeEnvironment(yard);
        string scenePath = Path.Combine(folder, StressScene.ScenePath);
        string environmentPath = Path.Combine(folder, StressScene.EnvironmentPath);
        string? sceneFolder = Path.GetDirectoryName(scenePath);
        string? environmentFolder = Path.GetDirectoryName(environmentPath);
        if (sceneFolder != null)
        {
            Directory.CreateDirectory(sceneFolder);
        }
        if (environmentFolder != null)
        {
            Directory.CreateDirectory(environmentFolder);
        }
        File.WriteAllText(scenePath, scene);
        File.WriteAllText(environmentPath, environment);
        Console.WriteLine("Wrote " + scenePath + " and " + environmentPath + ": " + counts.ToString());
    }

    private static string? ReadText(string[] args, string name)
    {
        for (int i = 0; i + 1 < args.Length; i++)
        {
            if (args[i] == name)
            {
                return args[i + 1];
            }
        }

        return null;
    }

    private static int Play(Game game, bool stress, bool profiling, bool driving, bool carrying, PressingHand? presser, long drawnFrom)
    {
        if (game.Direction is not null)
        {
            DirectTheYard(game.Direction, game.Names);
        }

        Entity bellEntity = game.Names.Find(new EntityId(1));
        FlowGraph bell = game.Flow.Load("Flows/Bell.slflow");
        game.Flow.Start(bell, game.Flow.CreateContext(Entity.None, bellEntity));
        TimeSpan step = TimeSpan.FromSeconds(1.0 / 60);
        float[] mixed = new float[FramesPerStep * AudioFormat.Channels];
        bool mixing = game.Engine.Sound is not null && !game.Engine.Sound.IsPulled;
        bool clicking = game.Engine.Graphics is null && game.Engine.Input is not null;
        bool manual = game.Engine.Time.IsManual;
        TimeSpan before = TimeSpan.Zero;
        DrivingHand? hand = null;
        if (driving && game.Engine.Input is not null)
        {
            hand = new DrivingHand(game, new EntityId(0x12));
        }

        CarryingHand? carrier = null;
        if (carrying && game.Engine.Input is not null)
        {
            carrier = new CarryingHand(game, new EntityId(0x13));
        }

        int frame = 0;
        FrameTimes times = new FrameTimes();
        MarkTimes marks = new MarkTimes();
        long last = System.Diagnostics.Stopwatch.GetTimestamp();
        while (true)
        {
            if (hand is not null)
            {
                hand.Update((float)step.TotalSeconds);
            }
            else if (carrier is not null)
            {
                carrier.Update((float)step.TotalSeconds);
            }
            else if (presser is not null)
            {
                presser.Update();
            }
            else if (clicking && frame + 1 == PointFrame)
            {
                Entity keeper = game.Names.Find(new EntityId(4));
                ClickOn(game, keeper);
            }
            else if (clicking && frame == PointFrame)
            {
                game.Engine.Input!.Events.Add(InputEvent.ButtonUp(MouseButton.Left));
            }

            if (manual)
            {
                game.Engine.Time.Advance(step);
            }

            if (drawnFrom > 0 && game.Graphics is not null)
            {
                game.Graphics.MainView.Enabled = frame >= drawnFrom;
            }

            if (!game.RunFrame())
            {
                break;
            }

            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            double frameMilliseconds = System.Diagnostics.Stopwatch.GetElapsedTime(last, now).TotalMilliseconds;
            last = now;
            times.Add(frame, frameMilliseconds);
            marks.Add(frame, game.Frame.Profile);

            if (mixing)
            {
                game.Engine.Sound!.Render(mixed);
            }

            frame++;
            if (stress || hand is not null || carrier is not null || presser is not null)
            {
                continue;
            }

            TimeSpan played = game.Engine.Time.Total;
            bool saving;
            bool loading;
            if (manual)
            {
                saving = frame == SaveFrame;
                loading = frame == LoadFrame;
            }
            else
            {
                saving = before < SaveTime && played >= SaveTime;
                loading = before < LoadTime && played >= LoadTime;
            }

            before = played;
            if (saving)
            {
                game.Saves.Write("Courtyard", SaveKindType.Manual);
                Console.WriteLine("  saving");
            }
            else if (loading)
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

        if (stress)
        {
            PrintStressEnd(game, frame, times);
        }
        else
        {
            PrintEnd(game, frame);
        }

        if (hand is not null)
        {
            hand.PrintEnd();
        }

        if (carrier is not null)
        {
            carrier.PrintEnd();
        }

        marks.Print();
        if (profiling)
        {
            PrintProfile(game);
        }

        return 0;
    }

    // With no window nobody clicks, so the program does as a hand would: the pointer to where the thing is seen, and a press.
    internal static void ClickOn(Game game, Entity thing)
    {
        Vector3 place = game.Transforms.GetWorldPosition(thing) + new Vector3(0, ClickHeight, 0);
        Click(game, place);
    }

    internal static void Click(Game game, Vector3 place)
    {
        Vector2 pixel;
        if (game.Input is null || !game.Input.Pointer.TryGetPixel(place, out pixel))
        {
            return;
        }

        game.Engine.Input!.Events.Add(InputEvent.MouseMoved(pixel.X, pixel.Y));
        game.Engine.Input.Events.Add(InputEvent.ButtonDown(MouseButton.Left));
    }

    private static bool HasSwitch(string[] args, string name)
    {
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == name)
            {
                return true;
            }
        }

        return false;
    }

    // The scene's start camera (orthographic, 15 m high, on a boom from the south-east and above) is swung by a sequence; the day's
    // light is the scene's environment, held at 18:00.
    private static void DirectTheYard(DirectionManager direction, EntityNames names)
    {
        Entity camera = names.Find(new EntityId(10));
        Sequence? sweep = direction.Library.FindSequence("Sequences/Sweep.slsequence");
        if (sweep is not null)
        {
            direction.Sequences.Play(sweep, camera);
        }
    }

    private static void PrintEnd(Game game, int frames)
    {
        CourtyardKit kit = game.Modules.Get<CourtyardKit>();
        CharacterTrait trait = game.Modules.Get<CharacterExtension>().Trait!;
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
            string ground = "no ground found";
            FeetState? feet = game.Animation.Animators.GetTrait(walker, trait.Slot) as FeetState;
            if (feet is not null && feet.Ground[FeetState.Left].Found && feet.Ground[FeetState.Right].Found)
            {
                float under = place.Y + feet.Ground[FeetState.Left].Point.Y;
                ground = "feet on the ground at " + under.ToString("0.00", CultureInfo.InvariantCulture) + " m";
            }

            Console.WriteLine("  " + game.Names.GetName(walker).PadRight(5) + " at " + at + " in " + state + ", " + body + ", " + steps + " steps, head at " + height + " m, " + ground);
        }

        Tag bows = game.Tags.Get("Keeper.Bows");
        Console.WriteLine("Bows counted by the timeline's effect: " + game.Facts.GetInt(bows));

        if (game.Audio is not null)
        {
            AudioStatistics heard = new AudioStatistics();
            game.Audio.GetStatistics(ref heard);
            MusicStatistics music = new MusicStatistics();
            MusicPlayer? player = game.Modules.Get<MusicExtension>().Player;
            if (player is not null)
            {
                player.GetStatistics(ref music);
            }

            Console.WriteLine("Sounds started: " + heard.Started + "; playing now " + heard.Sounds + " (" + heard.Placed + " placed), " + heard.Emitters + " emitter, " + music.Voices + " ambience voice");
        }

        if (game.Direction is not null)
        {
            DirectionStatistics directed = new DirectionStatistics();
            game.Direction.GetStatistics(ref directed);
            float yaw = 0;
            if (game.Direction.Booms.Has(game.Direction.Shown))
            {
                yaw = game.Direction.Booms.GetShownYaw(game.Direction.Shown);
            }

            string turned = yaw.ToString("0.0", CultureInfo.InvariantCulture);
            Console.WriteLine("Direction: " + directed.Cameras + " cameras, " + directed.Booms + " booms, the shown one turned to " + turned + " degrees; " + directed.Sequences + " sequence playing; the mood built " + directed.MoodBuilds + " times");
        }

        CameraDirector? director = game.Modules.Get<CameraExtension>().Director;
        if (director is not null)
        {
            Console.WriteLine("Camera: " + game.Names.GetName(director.Live) + " live, " + director.Count + " on the stack, " + director.Switches + " switches");
        }

        DayLight? light = game.Modules.Get<AtmosphereExtension>().Light;
        if (light is not null)
        {
            string hour = game.Clock.Hour.ToString("0.00", CultureInfo.InvariantCulture);
            Console.WriteLine("Environment: day " + game.Clock.Day + " at " + hour + " h, the light written " + light.Writes + " times");
        }

        if (game.UI is not null && kit.Interface is not null)
        {
            UIStatistics shown = game.UI.Statistics;
            string bell = "not seen";
            MarkerPlace place;
            if (kit.Interface.TryGetBellPlace(out place) && place.IsShown)
            {
                bell = "at " + place.Position.X.ToString("0", CultureInfo.InvariantCulture) + ", " + place.Position.Y.ToString("0", CultureInfo.InvariantCulture);
            }

            Stage stage = kit.Interface.Stage;
            Console.WriteLine("Interface: " + shown.Layers + " layers, the bell's marker " + bell + " in the layout; " + shown.StagesShown + " of " + shown.Stages + " stage shown, " + stage.Width + " by " + stage.Height + " pixels");
        }
    }

    // The stress run's end: the frames' times after the first second and what was drawn.
    private static void PrintStressEnd(Game game, int frames, FrameTimes times)
    {
        Console.WriteLine();
        Console.WriteLine(frames + " frames played; after the first 60: " + times.Describe());
        if (game.Graphics is not null)
        {
            Straylight.Framework.Graphics.GraphicsStatistics drawn = game.Graphics.Statistics;
            Console.WriteLine("Graphics: " + drawn.ToString());
        }
    }

    // The main view's renderer, step by step, averaged over its last window of frames: CPU and GPU milliseconds a frame.
    private static void PrintProfile(Game game)
    {
        if (game.Graphics is null)
        {
            return;
        }

        RenderProfile profile = game.Graphics.MainView.Renderer.Profile;
        Console.WriteLine("Renderer, over its last " + profile.Window + " frames, in milliseconds a frame (CPU, GPU):");
        ReadOnlySpan<string> names = profile.Names;
        ReadOnlySpan<int> depths = profile.Depths;
        ReadOnlySpan<double> cpu = profile.CpuMilliseconds;
        ReadOnlySpan<double> gpu = profile.GpuMilliseconds;
        for (int i = 0; i < profile.Count; i++)
        {
            string name = new string(' ', 2 + (depths[i] * 2)) + names[i];
            string cpuText = cpu[i].ToString("0.000", CultureInfo.InvariantCulture);
            string gpuText = gpu[i].ToString("0.000", CultureInfo.InvariantCulture);
            Console.WriteLine(name.PadRight(28) + cpuText.PadLeft(9) + gpuText.PadLeft(9));
        }

        string frameCpu = profile.FrameCpuMilliseconds.ToString("0.000", CultureInfo.InvariantCulture);
        string frameGpu = profile.FrameGpuMilliseconds.ToString("0.000", CultureInfo.InvariantCulture);
        Console.WriteLine("  " + "whole frame".PadRight(26) + frameCpu.PadLeft(9) + frameGpu.PadLeft(9));
    }
}
