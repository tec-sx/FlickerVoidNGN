using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using Straylight.Engine.Managers.Graphics;
using Straylight.Engine.Managers.Graphics.Cameras;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Rendering;
using Straylight.Engine.Managers.Graphics.Windowing;
using Straylight.Engine.Managers.Sound;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Presentation.Music;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Flow;
using Straylight.Framework.Gameplay.Animation.Skeletons;
using Straylight.Framework.Presentation.Audio;
using Straylight.Framework.Presentation.Graphics;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;

namespace Straylight.Samples.Courtyard;

/// <summary>
/// The first program on the Straylight Framework: a game with the Music extension and one small kit loads a courtyard, plays it in
/// steps of 1/60 s and prints what its keepers decide and do. A bell rings after four seconds and they gather and bow; the game is
/// saved at five seconds and laid back at seven. The keepers' rig, clips and models are made in memory before the game starts
/// (<see cref="KeeperBody"/>, <see cref="CourtyardLooks"/>). With no window it draws nothing; <c>--window</c> draws the courtyard
/// in one, from above at an angle in the evening light, and <c>--validation</c> turns the graphics device's checks on. It is heard
/// from the middle of the yard, turned as the camera looks: the bell, the keepers' bows, the lantern's hum, the wind and the birds
/// of the evening; with no device the program mixes the sound itself, and <c>--sound</c> plays it on the machine's.
/// <c>--frames N</c> plays N frames (600 when not given, 0 for no end), <c>--seed N</c> changes their walks.
/// </summary>
public static class Program
{
    private const int SaveFrame = 300;
    private const int LoadFrame = 420;
    private const int FramesPerStep = AudioFormat.SampleRate / 60;

    public static int Main(string[] args)
    {
        string content = Path.Combine(AppContext.BaseDirectory, "Content");
        using FolderSource files = new FolderSource(content);
        MemoryFileSource made = new MemoryFileSource("made", false);
        Skeleton keeper = KeeperBody.ReadSkeleton(content);
        float[] reach = CourtyardLooks.Add(keeper, made);
        KeeperBody.Add(keeper, reach, made);
        GameOptions defaults = new GameOptions();
        defaults.Engine.ManualTime = true;
        defaults.Engine.Workers = 0;
        defaults.Engine.Log.Outputs = new ILogOutput[] { new ConsoleLogOutput() };
        defaults.Engine.Resources.Sources = new IFileSource[] { files, made };
        defaults.TagsFile = "Tags.sltags";
        defaults.StartScene = "Scenes/Courtyard.slscene";
        defaults.Modules = new GameModule[] { new MusicExtension(), new CourtyardKit() };
        defaults.FrameLimit = 600;
        defaults.Seed = 1;
        defaults.Engine.Sound = new SoundOptions();
        defaults.Engine.Sound.OpenDevice = HasSwitch(args, "--sound");
        if (HasSwitch(args, "--window"))
        {
            defaults.Engine.Graphics = new GraphicsOptions();
            defaults.Engine.Graphics.Window = new WindowOptions();
            defaults.Engine.Graphics.Window.Title = "Straylight: courtyard";
            defaults.Engine.Graphics.Device.Validation = HasSwitch(args, "--validation");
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

        int result = Play(game);
        game.Dispose();
        return result;
    }

    private static int Play(Game game)
    {
        if (game.Graphics is not null)
        {
            LookAtCourtyard(game.Graphics.MainView);
        }

        if (game.Audio is not null)
        {
            HearFromTheYard(game.Audio);
        }

        // An evening, so the birds sing.
        game.Clock.Set(0, 18);
        Entity bellEntity = game.Names.Find(new EntityId(1));
        FlowGraph bell = game.Flow.Load("Flows/Bell.slflow");
        game.Flow.Start(bell, game.Flow.CreateContext(Entity.None, bellEntity));
        TimeSpan step = TimeSpan.FromSeconds(1.0 / 60);
        float[] mixed = new float[FramesPerStep * AudioFormat.Channels];
        bool mixing = game.Engine.Sound is not null && !game.Engine.Sound.HasDevice;
        int frame = 0;
        while (true)
        {
            game.Engine.Time.Advance(step);
            if (!game.RunFrame())
            {
                break;
            }

            if (mixing)
            {
                game.Engine.Sound!.Render(mixed);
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

    // Orthographic, 15 m high, from the south-east and above, as the game is seen; a low warm sun from the west.
    private static void LookAtCourtyard(RenderView view)
    {
        CameraProjection lens = CameraProjection.Orthographic(15, 0.1f, 100);
        Vector3 eye = new Vector3(18, 20, 18);
        Matrix4x4 looking = Matrix4x4.CreateLookAt(eye, Vector3.Zero, Vector3.UnitY);
        Matrix4x4 pose;
        Matrix4x4.Invert(looking, out pose);
        Quaternion turn = Quaternion.CreateFromRotationMatrix(pose);
        view.Camera = CameraSetup.FromPose(in lens, eye, turn);
        LightingMood mood = view.Mood;
        mood.SunDirection = Vector3.Normalize(new Vector3(0.8f, -0.45f, 0.35f));
        mood.SunColor = new Vector3(1, 0.78f, 0.55f);
        mood.SunIntensity = 2.2f;
        mood.Ambient = 0.25f;
    }

    private static void PrintEnd(Game game, int frames)
    {
        CourtyardKit kit = game.Modules.Get<CourtyardKit>();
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

        FrameProfile profile = game.Frame.Profile;
        Console.WriteLine("The last frame, in microseconds:");
        for (int i = 0; i < profile.Count; i++)
        {
            double microseconds = profile.GetMilliseconds(i) * 1000;
            Console.WriteLine("  " + profile.GetName(i).PadRight(12) + microseconds.ToString("0.0", CultureInfo.InvariantCulture));
        }
    }
}
