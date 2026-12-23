using System.IO;
using Straylight.Framework;
using Straylight.Framework.Behaviour;
using Straylight.Framework.Entities;
using Straylight.Framework.Flow;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;
using Straylight.Extensions.Props;
using Straylight.Extensions.Vehicles;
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
/// A small kit, as the module contract asks: it declares a component kind (<c>walker</c>), a task (<c>pickPoint</c>), a flow node
/// (<c>ring</c>) and a system, each to the part that owns that kind of thing, and keeps its walkers in its own table. Its keepers
/// walk by the Navigation part's <c>moveTo</c>, round what stands in the courtyard, and bow to the bell by the Animation part's
/// <c>playTimeline</c>. Where the game reads input it adds the player's hand (<see cref="ControlSystem"/>): pointing at what is in the
/// yard, and quitting; its interface (<see cref="CourtyardInterface"/>): notes, a keeper on a stage and a marker over the bell; and the pages and HUD parts
/// it pushes into the Interface kit (<see cref="CourtyardHud"/>).
/// </summary>
public sealed class CourtyardKit : GameModule
{
    public const string TreePath = "Trees/Keeper.slstates";

    public readonly ComponentTable<Walker> Walkers = new ComponentTable<Walker>();

    public Game Game = null!;
    public ReportSystem Report = null!;

    /// <summary>The kit's interface; null where the game has none.</summary>
    public CourtyardInterface? Interface;

    /// <summary>The pages and HUD parts the courtyard pushes into the Interface kit; null where the game has no interface.</summary>
    public CourtyardHud? Hud;

    /// <summary>The player's rides; null where the game lists no vehicles or no driving.</summary>
    public RideSystem? Rides;

    /// <summary>The player's hands; null where the game lists no props or no handling.</summary>
    public HandSystem? Hands;
    public StateTree Tree = null!;
    public Tag GatherKey;
    public Tag GoalKey;
    public Tag RandomStream;

    public override string Name
    {
        get
        {
            return "Courtyard";
        }
    }

    public override void Load(Game game)
    {
        Game = game;
        game.Components.Register(new WalkerKind(this));
        game.Behaviour.Tasks.Register("pickPoint", ReadPickPoint);
        game.Flow.Nodes.Register("ring", ReadRing);
        game.Flow.Nodes.SetStart("ring", "{ \"signal\": \"\" }");
        Report = new ReportSystem(this);
        game.Frame.Add(FramePhaseType.Presentation, Report);
        AddRides(game);
        AddHands(game);
        if (game.Input is not null)
        {
            game.Frame.Add(FramePhaseType.Logic, new ControlSystem(game, game.Input, Rides, Hands));
        }

        GatherKey = game.Tags.Declare("Keeper.Gather");
        GoalKey = game.Tags.Declare("Keeper.Goal");
        RandomStream = game.Tags.Declare("Random.Courtyard");
    }

    public override void Start(Game game)
    {
        Tree = game.Behaviour.LoadTree(TreePath);
        if (game.UI is not null)
        {
            Interface = new CourtyardInterface(game, game.UI);
            game.Frame.Add(FramePhaseType.Interface, Interface);
            AddHud(game);
        }
    }

    private void AddRides(Game game)
    {
        VehiclesExtension? vehicles;
        DrivingKit? driving;
        if (!game.Modules.TryGet(out vehicles) || !game.Modules.TryGet(out driving))
        {
            return;
        }

        Rides = new RideSystem(this, vehicles!.Vehicles, driving!.Boardings);
        game.Frame.Add(FramePhaseType.Logic, Rides);
    }

    private void AddHands(Game game)
    {
        PropsExtension? props;
        HandlingKit? handling;
        if (!game.Modules.TryGet(out props) || !game.Modules.TryGet(out handling))
        {
            return;
        }

        Hands = new HandSystem(game, props!.Props, handling!.Hands);
        game.Frame.Add(FramePhaseType.Logic, Hands);
    }

    private void AddHud(Game game)
    {
        InterfaceKit? kit;
        if (!game.Modules.TryGet<InterfaceKit>(out kit) || kit is null || kit.Hud is null)
        {
            return;
        }

        InteractionKit? interaction;
        InventoryKit? inventory;
        MapKit? map;
        DialogueKit? dialogue;
        StoryKit? story;
        game.Modules.TryGet<InteractionKit>(out interaction);
        game.Modules.TryGet<DialogueKit>(out dialogue);
        game.Modules.TryGet<StoryKit>(out story);
        game.Modules.TryGet<InventoryKit>(out inventory);
        game.Modules.TryGet<MapKit>(out map);
        Interactions? interactions = null;
        Inventories? inventories = null;
        Maps? maps = null;
        if (interaction is not null)
        {
            interactions = interaction.Interactions;
        }

        if (inventory is not null)
        {
            inventories = inventory.Inventories;
        }

        if (map is not null)
        {
            maps = map.Maps;
        }

        Conversations? conversations = null;
        Kits.Story.Quests? quests = null;
        if (dialogue is not null)
        {
            conversations = dialogue.Conversations;
        }

        if (story is not null)
        {
            quests = story.Quests;
        }

        AttributesKit? attributes;
        AbilitiesKit? abilities;
        DrivingKit? driving;
        game.Modules.TryGet<AttributesKit>(out attributes);
        game.Modules.TryGet<AbilitiesKit>(out abilities);
        game.Modules.TryGet<DrivingKit>(out driving);
        Hud = new CourtyardHud(game, kit, interactions, inventories, maps, conversations, quests, attributes, abilities, driving);
        game.Frame.Add(FramePhaseType.Interface, Hud);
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
