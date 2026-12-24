using System;
using System.Globalization;
using System.Numerics;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Acts;
using Straylight.Extensions.Atmosphere;
using Straylight.Extensions.Boids;
using Straylight.Extensions.Camera;
using Straylight.Extensions.Character;
using Straylight.Extensions.Character.Feet;
using Straylight.Extensions.Debug;
using Straylight.Extensions.Music;
using Straylight.Extensions.Music.Playing;
using Straylight.Extensions.Props;
using Straylight.Extensions.Senses;
using Straylight.Extensions.Vehicles;
using Straylight.Framework;
using Straylight.Framework.Animation.Skeletons;
using Straylight.Framework.Audio;
using Straylight.Framework.Direction;
using Straylight.Framework.Direction.Sequences;
using Straylight.Framework.Entities;
using Straylight.Framework.Flow;
using Straylight.Framework.Rules;
using Straylight.Framework.UI;
using Straylight.Framework.UI.Markers;
using Straylight.Framework.UI.Stages;
using Straylight.Kits.Abilities;
using Straylight.Kits.Attributes;
using Straylight.Kits.Creatures;
using Straylight.Kits.Dialogue;
using Straylight.Kits.Driving;
using Straylight.Kits.Handling;
using Straylight.Kits.Interaction;
using Straylight.Kits.Interface;
using Straylight.Kits.Inventory;
using Straylight.Kits.Map;
using Straylight.Kits.Story;

namespace Straylight.Samples.Courtyard;

/// <summary>
/// The first game on the Straylight Framework: every kit, the extensions but Terrain, Water, Foliage and Architect, and one small kit of
/// its own (<see cref="CourtyardKit"/>) in a courtyard whose keepers decide and walk, their feet stood on the yard's ground. Their rig,
/// clips and models are made in memory before the game starts (<see cref="KeeperBody"/>, <see cref="CourtyardLooks"/>). A bell rings
/// after four seconds and they gather and bow. The yard is seen through the scene's camera, held on a boom from above at an angle and swung slowly
/// by a sequence, in the evening's light, and heard from its middle, turned as the camera looks. A click tells what is under the
/// pointer and F10 ends the game (Escape and Tab open the Interface kit's hub). Run with no window it is the engine's gate: it prints
/// what the keepers do, a hand (<see cref="Hand"/>) does what its options say, and it tells how the run ended.
/// </summary>
public sealed class CourtyardGame : GameSetup
{
    /// <summary>The frames a run of the car or of the crate takes.</summary>
    private const int HandFrames = 1200;

    private string? _presses;
    private bool _drives;
    private bool _carries;
    private bool _stressed;
    private bool _isNight;
    private Hand? _hand;
    private NightWatch? _night;

    public override string Help
    {
        get
        {
            return """
                The courtyard's own:
                  --press 0x3,Enter,Tab    clicks on who has that id and presses those keys, one every half second
                  --drive                  gets into the yard's car, hitches the trailer, drives and leaves it
                  --carry                  takes the yard's crate, puts it down, takes it again and throws it
                  --night                  the night watch: a keeper must miss the player in the dark and notice them under a lamp
                  --stress                 the yard grown: --lights N, --shadowed N, --props N, --crowd N, --fog N
                  --write-stress Folder    writes the grown yard into a content folder, for the editor to open

                """;
        }
    }

    protected override GameModule[] CreateModules()
    {
        return new GameModule[]
        {
            new MusicExtension(), new CameraExtension(), new AtmosphereExtension(), new CharacterExtension(), new ActsExtension(),
            new BoidsExtension(), new SensesExtension(), new PropsExtension(), new VehiclesExtension(), new CreaturesKit(),
            new DebugExtension(), new InteractionKit(), new DrivingKit(), new HandlingKit(), new InventoryKit(), new AttributesKit(),
            new AbilitiesKit(), new MapKit(), new DialogueKit(), new StoryKit(), new InterfaceKit(), new CourtyardKit(),
        };
    }

    public override void Configure(GameOptions options, string contentFolder)
    {
        base.Configure(options, contentFolder);
        options.Seed = 1;
        MemoryFileSource made = new MemoryFileSource("made", false);
        Skeleton keeper = KeeperBody.ReadSkeleton(contentFolder);
        float[] reach = CourtyardLooks.Add(keeper, made);
        KeeperBody.Add(keeper, reach, made);
        options.Engine.Resources.Add(made);
        CommandLine line = options.Arguments;
        _presses = line.Read("--press");
        _drives = line.Has("--drive");
        _carries = line.Has("--carry");
        _isNight = line.Has("--night");
        _stressed = line.Has("--stress");
        if (_drives || _carries)
        {
            options.FrameLimit = HandFrames;
        }

        if (_isNight)
        {
            options.StartScene = NightWatch.ScenePath;
        }

        string? writeTo = line.Read("--write-stress");
        if (_stressed || writeTo is not null)
        {
            StressCounts counts = StressCounts.Read(line);
            Console.WriteLine("Stress yard: " + counts);
            StressScene.Add(contentFolder, counts, made);
            options.StartScene = StressScene.ScenePath;
            ReportSystem.Quiet = true;
            if (writeTo is not null)
            {
                StressScene.Write(made, writeTo);
            }
        }
    }

    /// <summary>The sequence that swings the camera and the bell start, and so does the hand the options name, or the gate's with no window.</summary>
    public override void Begin(Game game)
    {
        if (_isNight)
        {
            _night = new NightWatch(game);
            game.Frame.Add(FramePhaseType.Settled, _night);
            return;
        }

        if (game.Direction is not null)
        {
            DirectTheYard(game.Direction, game.Names);
        }

        Entity bellEntity = game.Names.Find(new EntityId(1));
        FlowGraph bell = game.Flow.Load("Flows/Bell.slflow");
        RuleContext context = game.Flow.CreateContext(Entity.None, bellEntity);
        game.Flow.Start(bell, context);
        _hand = ChooseHand(game);
        if (_hand is not null)
        {
            game.Frame.Add(FramePhaseType.Settled, _hand);
        }
    }

    public override int Finish(Game game)
    {
        if (_night is not null)
        {
            return _night.PrintEnd() ? 0 : 1;
        }

        if (!_stressed)
        {
            PrintEnd(game);
        }

        if (_hand is not null)
        {
            _hand.PrintEnd();
        }

        GateHand? gate = _hand as GateHand;
        return gate is not null && gate.Failed ? 1 : 0;
    }

    private Hand? ChooseHand(Game game)
    {
        if (_drives)
        {
            return new DrivingHand(game, new EntityId(0x12));
        }

        if (_carries)
        {
            return new CarryingHand(game, new EntityId(0x13));
        }

        if (_presses is not null)
        {
            return new PressingHand(game, _presses);
        }

        if (game.Engine.Graphics is null && !_stressed)
        {
            return new GateHand(game);
        }

        return null;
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

    private static void PrintEnd(Game game)
    {
        CourtyardKit kit = game.Modules.Get<CourtyardKit>();
        CharacterTrait trait = game.Modules.Get<CharacterExtension>().Trait!;
        Console.WriteLine();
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
}
