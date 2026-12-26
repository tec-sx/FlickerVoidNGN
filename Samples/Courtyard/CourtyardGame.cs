using System;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Props;
using Straylight.Extensions.Vehicles;
using Straylight.Framework;
using Straylight.Framework.Animation.Skeletons;
using Straylight.Framework.Behaviour;
using Straylight.Framework.Direction;
using Straylight.Framework.Direction.Sequences;
using Straylight.Framework.Entities;
using Straylight.Framework.Flow;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;
using Straylight.Kits.Abilities;
using Straylight.Kits.Attributes;
using Straylight.Kits.Dialogue;
using Straylight.Kits.Driving;
using Straylight.Kits.Handling;
using Straylight.Kits.Interaction;
using Straylight.Kits.Interface;
using Straylight.Kits.Inventory;
using Straylight.Kits.Map;
using Straylight.Kits.Story;
using Straylight.Samples.Courtyard.Interface;

namespace Straylight.Samples.Courtyard;

/// <summary>
/// The first game on the Straylight Framework: every kit, the extensions but Terrain, Water, Foliage and Architect
/// (<c>Config/Build.props</c>), and a few things of its own in a courtyard whose keepers decide and walk, their feet stood on the yard's ground. Their rig,
/// clips and models are made in memory before the game starts (<see cref="KeeperBody"/>, <see cref="CourtyardLooks"/>). A bell rings
/// after four seconds and they gather and bow. The yard is seen through the scene's camera, held on a boom from above at an angle and swung slowly
/// by a sequence, in the evening's light, and heard from its middle, turned as the camera looks. A click tells what is under the
/// pointer and F10 ends the game (Escape and Tab open the Interface kit's hub). Run with no window it is the engine's gate: it prints
/// what the keepers do, a hand (<see cref="Hand"/>) does what its options say, and it tells how the run ended.
/// </summary>
public sealed class CourtyardGame : GameSetup
{
    public const string TreePath = "Trees/Keeper.slstates";

    /// <summary>The frames a run of the car or of the crate takes.</summary>
    private const int HandFrames = 1200;

    public readonly ComponentTable<Walker> Walkers = new ComponentTable<Walker>();

    public Game Game = null!;

    /// <summary>The yard's own interface; null where the game has none.</summary>
    public CourtyardInterface? Interface;
    public StateTree Tree = null!;
    public Tag GatherKey;
    public Tag GoalKey;
    public Tag RandomStream;

    private ReportSystem _report = null!;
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
        return GameModules.Create();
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

    /// <summary>
    /// Declares what is the yard's own, each thing to the part that owns that kind: a component kind (<c>walker</c>), a task
    /// (<c>pickPoint</c>), a flow node (<c>ring</c>) and systems, the player's hand among them where the game reads input.
    /// </summary>
    public override void Load(Game game)
    {
        Game = game;
        game.Components.Register(new WalkerKind(this));
        game.Behaviour.Tasks.Register("pickPoint", ReadPickPoint);
        game.Flow.Nodes.Register("ring", ReadRing);
        game.Flow.Nodes.SetStart("ring", "{ \"signal\": \"\" }");
        _report = new ReportSystem(this);
        game.Frame.Add(FramePhaseType.Presentation, _report);
        RideSystem rides = new RideSystem(game, game.Modules.Get<VehiclesExtension>().Vehicles, game.Modules.Get<DrivingKit>().Boardings);
        game.Frame.Add(FramePhaseType.Logic, rides);
        HandSystem hands = new HandSystem(game, game.Modules.Get<PropsExtension>().Props, game.Modules.Get<HandlingKit>().Hands);
        game.Frame.Add(FramePhaseType.Logic, hands);
        if (game.Input is not null)
        {
            game.Frame.Add(FramePhaseType.Logic, new ControlSystem(game, game.Input, rides, hands));
        }

        GatherKey = game.Tags.Declare("Keeper.Gather");
        GoalKey = game.Tags.Declare("Keeper.Goal");
        RandomStream = game.Tags.Declare("Random.Courtyard");
    }

    /// <summary>With an interface, the yard's own (<see cref="CourtyardInterface"/>) and what it pushes into the Interface kit (<see cref="CourtyardHud"/>).</summary>
    public override void Start(Game game)
    {
        Tree = game.Behaviour.LoadTree(TreePath);
        InterfaceKit kit = game.Modules.Get<InterfaceKit>();
        if (game.UI is null || kit.Hud is null)
        {
            return;
        }

        Interactions interactions = game.Modules.Get<InteractionKit>().Interactions;
        Inventories inventories = game.Modules.Get<InventoryKit>().Inventories;
        Maps maps = game.Modules.Get<MapKit>().Maps;
        Conversations conversations = game.Modules.Get<DialogueKit>().Conversations;
        Quests quests = game.Modules.Get<StoryKit>().Quests;
        AttributesKit attributes = game.Modules.Get<AttributesKit>();
        AbilitiesKit abilities = game.Modules.Get<AbilitiesKit>();
        DrivingKit driving = game.Modules.Get<DrivingKit>();
        CourtyardHud hud = new CourtyardHud(game, kit, interactions, inventories, maps, conversations, quests, attributes, abilities, driving);
        game.Frame.Add(FramePhaseType.Interface, hud);
        Interface = new CourtyardInterface(game, game.UI, kit);
        game.Frame.Add(FramePhaseType.Interface, Interface);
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
            _report.PrintEnd();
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

    private PickPointTask ReadPickPoint(FieldReader fields)
    {
        return new PickPointTask(this);
    }

    private FlowNode ReadRing(FieldReader fields)
    {
        Tag tag = fields.KnownTag("signal"u8, Game.Tags);
        return new RingNode(this, tag);
    }
}
