using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using Straylight.Engine.Managers.Graphics;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Rendering;
using Straylight.Engine.Managers.Graphics.Windowing;
using Straylight.Engine.Managers.Input;
using Straylight.Engine.Managers.Sound;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Gameplay.Character;
using Straylight.Extensions.Interface.Debug;
using Straylight.Extensions.Presentation.Camera;
using Straylight.Extensions.Presentation.Environment;
using Straylight.Extensions.Presentation.Music;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Flow;
using Straylight.Framework.Gameplay.Animation.Skeletons;
using Straylight.Framework.Interface.UI;
using Straylight.Framework.Interface.UI.Markers;
using Straylight.Framework.Interface.UI.Stages;
using Straylight.Framework.Presentation.Audio;
using Straylight.Framework.Presentation.Direction;
using Straylight.Framework.Presentation.Direction.Sequences;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;

namespace Straylight.Samples.Courtyard;

/// <summary>
/// The first program on the Straylight Framework: a game with the Music and Character extensions and one small kit loads a courtyard,
/// plays it in steps of 1/60 s (with a window, by the real clock until the window closes) and prints what its keepers decide and do; the keepers are characters, their feet stood on the yard's
/// ground. A bell rings after four seconds and they gather and bow; the game is
/// saved at five seconds and laid back at seven. The keepers' rig, clips and models are made in memory before the game starts
/// (<see cref="KeeperBody"/>, <see cref="CourtyardLooks"/>). It is seen through the scene's camera, held on a boom from above at an
/// angle and swung slowly by a sequence, shaken as the bell rings, in the evening's light laid as a mood. With no window it draws
/// nothing; <c>--window</c> draws the courtyard in one, and <c>--validation</c> turns the graphics device's checks on. It is heard
/// from the middle of the yard, turned as the camera looks: the bell, the keepers' bows, the lantern's hum, the wind and the birds
/// of the evening; with no device the program mixes the sound itself, and <c>--sound</c> plays it on the machine's.
/// It reads the player's hand through the input map <c>Input/Courtyard.slinput</c>: a click tells what is under the pointer and F10
/// ends the game (Escape and Tab open the Interface kit's hub); with no window the program clicks on a keeper itself at 4.5 seconds. <c>--frames N</c> plays N frames (600 when not given with no window, no end with one; 0 for no end), <c>--seed N</c> changes their walks.
/// </summary>
public static class Program
{
    private const int SaveFrame = 300;
    private const int LoadFrame = 420;
    private const int PointFrame = 270;
    private static readonly TimeSpan SaveTime = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan LoadTime = TimeSpan.FromSeconds(7);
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
        bool window = HasSwitch(args, "--window");
        defaults.Engine.ManualTime = !window;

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
        defaults.Engine.Input = true;
        defaults.InputMap = "Input/Courtyard.slinput";
        defaults.Engine.Sound = new SoundOptions();
        defaults.Engine.Sound.OpenDevice = HasSwitch(args, "--sound");
        if (window)
        {
            defaults.FrameLimit = 0;
            defaults.Engine.Graphics = new GraphicsOptions();
            defaults.Engine.Graphics.Window = new WindowOptions();
            defaults.Engine.Graphics.Window.Title = "Straylight: courtyard";
            defaults.Engine.Graphics.Device.Validation = HasSwitch(args, "--validation");
            defaults.Engine.Graphics.VSync = HasSwitch(args, "--vsync");
        }

        GameOptions options = GameOptions.FromArguments(args, defaults);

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

        bool profiling = HasSwitch(args, "--profile");
        if (profiling && game.Graphics is not null)
        {
            game.Graphics.MainView.Renderer.Profiling = true;
        }

        int result = Play(game, stress, profiling);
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

    private static int Play(Game game, bool stress, bool profiling)
    {
        if (game.Direction is not null)
        {
            DirectTheYard(game.Direction, game.Names);
        }

        if (game.Audio is not null)
        {
            HearFromTheYard(game.Audio);
        }

        Entity bellEntity = game.Names.Find(new EntityId(1));
        FlowGraph bell = game.Flow.Load("Flows/Bell.slflow");
        game.Flow.Start(bell, game.Flow.CreateContext(Entity.None, bellEntity));
        TimeSpan step = TimeSpan.FromSeconds(1.0 / 60);
        float[] mixed = new float[FramesPerStep * AudioFormat.Channels];
        bool mixing = game.Engine.Sound is not null && !game.Engine.Sound.HasDevice;
        bool clicking = game.Engine.Graphics is null && game.Engine.Input is not null;
        bool manual = game.Engine.Time.IsManual;
        TimeSpan before = TimeSpan.Zero;
        int frame = 0;
        FrameTimes times = new FrameTimes();
        long last = System.Diagnostics.Stopwatch.GetTimestamp();
        while (true)
        {
            if (clicking && frame + 1 == PointFrame)
            {
                ClickOn(game, new EntityId(4));
            }
            else if (clicking && frame == PointFrame)
            {
                game.Engine.Input!.Events.Add(InputEvent.ButtonUp(MouseButton.Left));
            }

            if (manual)
            {
                game.Engine.Time.Advance(step);
            }

            if (!game.RunFrame())
            {
                break;
            }

            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            double frameMilliseconds = System.Diagnostics.Stopwatch.GetElapsedTime(last, now).TotalMilliseconds;
            last = now;
            times.Add(frame, frameMilliseconds);

            if (mixing)
            {
                game.Engine.Sound!.Render(mixed);
            }

            frame++;
            if (stress)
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

        if (profiling)
        {
            PrintProfile(game);
        }

        return 0;
    }

    // With no window nobody clicks, so the program does as a hand would: the pointer to where the keeper is seen, and a press.
    private static void ClickOn(Game game, EntityId id)
    {
        Entity keeper = game.Names.Find(id);
        Vector3 place = game.Transforms.GetWorldPosition(keeper);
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

    // The ears stand in the middle of the yard at a person's height, turned as the camera looks (from the south-east).
    private static void HearFromTheYard(AudioManager audio)
    {
        Quaternion turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 4);
        audio.SetListener(new Vector3(0, 1.6f, 0), turn, Entity.None);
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
            float yaw = game.Direction.Booms.GetShownYaw(game.Direction.Shown);
            string turned = yaw.ToString("0.0", CultureInfo.InvariantCulture);
            Console.WriteLine("Direction: " + directed.Cameras + " cameras, " + directed.Booms + " booms, the shown one turned to " + turned + " degrees; " + directed.Sequences + " sequence playing; the mood built " + directed.MoodBuilds + " times");
        }

        CameraDirector? director = game.Modules.Get<CameraExtension>().Director;
        if (director is not null)
        {
            Console.WriteLine("Camera: " + game.Names.GetName(director.Live) + " live, " + director.Count + " on the stack, " + director.Switches + " switches");
        }

        DayLight? light = game.Modules.Get<EnvironmentExtension>().Light;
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

        FrameProfile profile = game.Frame.Profile;
        Console.WriteLine("The last frame, in microseconds:");
        for (int i = 0; i < profile.Count; i++)
        {
            double microseconds = profile.GetMilliseconds(i) * 1000;
            Console.WriteLine("  " + profile.GetName(i).PadRight(12) + microseconds.ToString("0.0", CultureInfo.InvariantCulture));
        }
    }

    // The stress run's end: the frames' times after the first second, the tables' sizes, and the CPU's rows of the last frame.
    private static void PrintStressEnd(Game game, int frames, FrameTimes times)
    {
        Console.WriteLine();
        Console.WriteLine(frames + " frames played; after the first 60: " + times.Describe());
        if (game.Graphics is not null)
        {
            Straylight.Framework.Presentation.Graphics.GraphicsStatistics drawn = game.Graphics.Statistics;
            Console.WriteLine("Graphics: " + drawn.ToString());
        }

        FrameProfile profile = game.Frame.Profile;
        Console.WriteLine("The last frame on the CPU, in milliseconds:");
        for (int i = 0; i < profile.Count; i++)
        {
            double milliseconds = profile.GetMilliseconds(i);
            Console.WriteLine("  " + profile.GetName(i).PadRight(16) + milliseconds.ToString("0.000", CultureInfo.InvariantCulture));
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
