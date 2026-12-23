using System;
using System.Numerics;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;
using Straylight.Framework.UI;
using Straylight.Framework.UI.Menus;
using Straylight.Extensions.Vehicles.Lamps;
using Straylight.Kits.Abilities;
using Straylight.Kits.Attributes;
using Straylight.Kits.Attributes.Numbers;
using Straylight.Kits.Attributes.Rolls;
using Straylight.Kits.Dialogue;
using Straylight.Kits.Driving;
using Straylight.Kits.Interaction;
using Straylight.Kits.Interaction.Interactables;
using Straylight.Kits.Interface;
using Straylight.Kits.Interface.Hud;
using Straylight.Kits.Interface.Menus;
using Straylight.Kits.Interface.Pages;
using Straylight.Kits.Interface.Title;
using Straylight.Kits.Inventory;
using Straylight.Kits.Map;
using Straylight.Kits.Map.Markers;
using Straylight.Kits.Story;
using Straylight.Samples.Courtyard.Interface.Hud;
using Straylight.Samples.Courtyard.Interface.Pages;

namespace Straylight.Samples.Courtyard.Interface;

/// <summary>
/// The courtyard's pages and HUD parts, pushed into the Interface kit's shell: the compass in the top strip, the minimap, the waypoint
/// and the tracked quest's next step at the top right, the offers of what the player points at in the action bar (the keys of driving
/// or the conversation in its place while the player drives or talks), and the ITEMS and MAP pages after GAME, the MAP page with the quests. Its turn, after the kit's and
/// paused or not, brings them up to date from the interactions, the maps, the conversation and the quests; it makes nothing each frame.
/// </summary>
public sealed class CourtyardHud : GameSystem
{
    public const int MaxMarks = 32;

    // Where the speedometer's bar is full, in kilometres an hour.
    private const float TopSpeed = 120;

    public static readonly LocalizedText ItemsPage = new LocalizedText("Interface.Page.Items", "ITEMS", "The page of what is carried.");
    public static readonly LocalizedText CharacterPage = new LocalizedText("Interface.Page.Character", "CHARACTER", "The page of what is carried, the attributes and the perks.");
    public static readonly LocalizedText SheetPage = new LocalizedText("Interface.Page.Sheet", "SHEET", "The section of the attributes.");
    public static readonly LocalizedText MapPage = new LocalizedText("Interface.Page.Map", "MAP", "The page of the map.");

    private readonly Game _game;
    private readonly InterfaceKit _kit;
    private readonly Interactions? _interactions;
    private readonly Maps? _maps;
    private readonly Conversations? _conversations;
    private readonly Kits.Story.Quests? _quests;
    private readonly Tag[] _choose = new Tag[ChoiceNode.MaxOptions];
    private readonly CompassMark[] _marks = new CompassMark[MaxMarks];
    private readonly AttributesKit? _attributes;
    private readonly DrivingKit? _driving;
    private readonly DrivingPrompt? _drivingPrompt;
    private bool _compassShown;
    private bool _drivingShown;
    private bool _talking;
    private InteractableDefinition? _pointed;
    private string _pointedKind = string.Empty;

    public CourtyardHud(Game game, InterfaceKit kit, Interactions? interactions, Inventories? inventories, Maps? maps, Conversations? conversations,
        Kits.Story.Quests? quests, AttributesKit? attributes = null, AbilitiesKit? abilities = null, DrivingKit? driving = null)
        : base("courtyard hud")
    {
        _game = game;
        _kit = kit;
        _interactions = interactions;
        _maps = maps;
        _conversations = conversations;
        _quests = quests;
        _attributes = attributes;
        _driving = driving;
        if (driving is not null)
        {
            DrivingKey[] keys = driving.GetKeys();
            _drivingPrompt = new DrivingPrompt(game, keys);
        }

        RunsWhilePaused = true;
        if (game.UI is not null)
        {
            game.UI.Views.AddSource(typeof(CourtyardHud).Assembly, null);
        }

        CourtyardTexts.Declare(game.Texts);
        Compass = new CompassModel();
        Waypoint = new WaypointPanel();
        Actions = new ActionsModel();
        Conversation = MakeConversation(game, kit);
        for (int i = 0; i < _choose.Length; i++)
        {
            _choose[i] = game.Tags.Declare(DialogueKit.ChooseActions[i]);
        }

        kit.AddTemplates("Views/CourtyardTemplates.xaml");
        kit.SetHudPart(HudPartType.TopRight, Waypoint);
        kit.SetHudPart(HudPartType.Bottom, Actions);
        if (inventories is not null)
        {
            Items = new ItemsContent(game, inventories);
            if (attributes is not null && abilities is not null)
            {
                Sheet = new SheetContent(new AttributeLines(game, attributes.Sheets));
                Perks = new SheetContent(new PerkLines(game, attributes.Sheets, abilities.Abilities));
                ItemsNode = new MenuNode(ItemsPage, Items, Array.Empty<MenuNode>());
                SheetNode = new MenuNode(SheetPage, Sheet, Array.Empty<MenuNode>());
                PerksNode = new MenuNode(CourtyardTexts.Perks, Perks, Array.Empty<MenuNode>());
                kit.AddHubPage(CharacterPage, new MenuNode[] { ItemsNode, SheetNode, PerksNode });
            }
            else
            {
                ItemsNode = kit.AddHubPage(ItemsPage, Items);
            }

            kit.HubKeyPage = ItemsNode;
        }

        if (maps is not null)
        {
            Map = new MapContent(game, maps);
            MapNode = kit.AddHubPage(MapPage, Map);
            if (quests is not null)
            {
                Map.Journal = new JournalModel(quests, game.Texts);
            }
        }
    }

    public CompassModel Compass { get; }

    public WaypointPanel Waypoint { get; }

    public ActionsModel Actions { get; }

    /// <summary>The action bar while a conversation goes on.</summary>
    public ConversationPanel Conversation { get; }

    /// <summary>The ITEMS page; null where the game has no inventories.</summary>
    public ItemsContent? Items { get; }

    public MenuNode? ItemsNode { get; }

    /// <summary>The player's attributes and what makes up each, beside ITEMS; null where the game has no attributes or no abilities.</summary>
    public SheetContent? Sheet { get; }

    public MenuNode? SheetNode { get; }

    public SheetContent? Perks { get; }

    public MenuNode? PerksNode { get; }

    /// <summary>The speedometer, on the HUD while the player drives.</summary>
    public SpeedModel Speed { get; } = new SpeedModel(TopSpeed);

    /// <summary>The MAP page; null where the game has no maps.</summary>
    public MapContent? Map { get; }

    public MenuNode? MapNode { get; }

    public override void Update(in FrameTime time)
    {
        UIManager? ui = _game.UI;
        if (ui is null)
        {
            return;
        }

        if (ui.Menus.IsAnyOpen)
        {
            UpdateNow();
            return;
        }

        UpdateTalk();
        if (!_talking)
        {
            UpdatePrompt();
        }

        UpdateWays();
        UpdateQuest();
        UpdateSpeed();
    }

    private void UpdateSpeed()
    {
        if (_driving is null)
        {
            return;
        }

        ref readonly DriveReading reading = ref _driving.Reading;
        bool isShown = !reading.Vehicle.IsNone;
        if (isShown)
        {
            IndicatorType indicators = reading.Indicators;
            Speed.ShowSpeed(reading.Speed, reading.IsReversing);
            Speed.ShowLamps(reading.IsLit, indicators == IndicatorType.Left || indicators == IndicatorType.Both,
                indicators == IndicatorType.Right || indicators == IndicatorType.Both);
            Speed.ShowState(reading.IsHandBrakeOn, reading.IsStalled, reading.Condition);
        }

        if (isShown != _drivingShown)
        {
            _drivingShown = isShown;
            _drivingPrompt!.Forget();
            _kit.SetHudPart(HudPartType.BottomRight, isShown ? Speed : null);
        }
    }

    /// <summary>The odds of the check the player would roll on the other, or none where nothing is rolled.</summary>
    private void ShowOdds(OddsModel odds, Tag check, Entity other)
    {
        CheckDefinition? definition = null;
        if (_attributes is not null && !check.IsNone)
        {
            definition = _attributes.Checks.Find(check);
        }

        if (definition is null)
        {
            odds.Hide();
            return;
        }

        RuleContext context = _game.Flow.CreateContext(_game.Player, other);
        float chance = _attributes!.Checks.GetOdds(definition, in context);
        AttributeDefinition? attribute = definition.Attribute.Value;
        LocalizedText name = definition.Name;
        if (attribute is not null)
        {
            name = attribute.Name;
        }

        odds.Show(_game.Texts.Get(in name), chance);
    }

    private static ConversationPanel MakeConversation(Game game, InterfaceKit kit)
    {
        KeyHint goOn = new KeyHint(CourtyardTexts.Continue, game.Tags.Declare(DialogueKit.AcceptAction));
        KeyHint leave = new KeyHint(CourtyardTexts.Leave, game.Tags.Declare(DialogueKit.BackAction));
        kit.AddHint(goOn);
        kit.AddHint(leave);
        return new ConversationPanel(goOn, leave);
    }

    /// <summary>The key of the action, as the player's device and bindings name it now; empty in a game without input.</summary>
    private string GetKey(Tag action)
    {
        if (_game.Input is null)
        {
            return string.Empty;
        }

        return _game.Input.Hints.Get(action);
    }

    private void UpdateTalk()
    {
        bool talking = _conversations is not null && _conversations.IsActive;
        if (talking != _talking)
        {
            _talking = talking;
            object part = Actions;
            if (talking)
            {
                part = Conversation;
            }

            _kit.SetHudPart(HudPartType.Bottom, part);
        }

        if (!talking)
        {
            return;
        }

        if (_conversations!.HasLine)
        {
            string speaker = string.Empty;
            SpeakerDefinition? who = _conversations.Speaker;
            if (who is not null)
            {
                speaker = _game.Texts.Get(in who.Name);
            }

            LocalizedText said = _conversations.Text;
            Conversation.ShowLine(speaker, _game.Texts.Get(in said), _conversations.LineWaits);
        }
        else
        {
            Conversation.HideLine();
        }

        ReadOnlySpan<ChoiceView> choices = _conversations.Choices;
        for (int i = 0; i < Conversation.Choices.Count; i++)
        {
            ChoiceSlot slot = Conversation.Choices[i];
            if (i >= choices.Length)
            {
                slot.Hide();
                continue;
            }

            ref readonly ChoiceView choice = ref choices[i];
            string key = GetKey(_choose[i]);
            string reason = string.Empty;
            if (!choice.IsAvailable && !choice.Reason.IsEmpty)
            {
                reason = _game.Texts.Get(in choice.Reason);
            }

            slot.Show(key, _game.Texts.Get(in choice.Text), choice.IsAvailable, reason);
            ShowOdds(slot.Odds, choice.Check, _conversations.Owner);
        }

        Conversation.SetHasChoices(choices.Length > 0);
    }

    /// <summary>The tracked quest's next step.</summary>
    private void UpdateQuest()
    {
        if (_quests is null)
        {
            return;
        }

        QuestDefinition? quest = _quests.Tracked;
        if (quest is null)
        {
            Waypoint.HideQuest();
            return;
        }

        string step = string.Empty;
        for (int i = 0; i < quest.Objectives.Length; i++)
        {
            QuestObjective objective = quest.Objectives[i];
            if (!_quests.IsDone(objective) && _quests.IsShown(objective))
            {
                step = _game.Texts.Get(in objective.Text);
                break;
            }
        }

        Waypoint.ShowQuest(_game.Texts.Get(in quest.Name), step);
    }

    private void UpdateNow()
    {
        FlowContent? flow = _kit.GameFlow;
        if (flow is null || _maps is null)
        {
            return;
        }

        string place = string.Empty;
        string line = string.Empty;
        string tracked = string.Empty;
        MapDefinition? map = _maps.Map;
        if (map is not null)
        {
            place = _game.Texts.Get(in map.Name);
            MapLayer? layer = _maps.Layer;
            if (layer is not null)
            {
                line = _game.Texts.Get(in layer.DisplayName);
            }
        }

        Entity marker = _maps.Tracked;
        if (!marker.IsNone)
        {
            LocalizedText name = _maps.GetName(marker);
            tracked = _game.Texts.Get(in name);
        }

        flow.SetNow(place, line, tracked);
    }

    private void UpdatePrompt()
    {
        if (_drivingShown)
        {
            ref readonly DriveReading reading = ref _driving!.Reading;
            _drivingPrompt!.Show(Actions.Prompt, in reading);
            Actions.SetPointing(true);
            return;
        }

        if (_interactions is null)
        {
            Actions.SetPointing(false);
            return;
        }

        Entity player = _game.Player;
        Entity focus = _interactions.GetFocus(player);
        Entity thing = _interactions.FindInteractable(focus);
        int at;
        if (thing.IsNone || !_interactions.Interactables.Table.TryGetRow(thing, out at))
        {
            Actions.SetPointing(false);
            return;
        }

        InteractableDefinition definition = _interactions.Interactables.Table.Rows[at].Definition;
        if (definition != _pointed)
        {
            _pointed = definition;
            _pointedKind = GetKindName(definition.Kind);
        }

        PromptModel prompt = Actions.Prompt;
        string pointed = _game.Texts.Get(in definition.Name);
        string kind = _pointedKind;
        if (pointed.Contains(kind, StringComparison.OrdinalIgnoreCase))
        {
            kind = string.Empty;
        }

        prompt.Show(pointed, kind);
        ReadOnlySpan<OfferView> offers = _interactions.GetOffers(player);
        for (int i = 0; i < prompt.Offers.Count; i++)
        {
            PromptOffer slot = prompt.Offers[i];
            if (i >= offers.Length)
            {
                slot.Hide();
                continue;
            }

            ref readonly OfferView offer = ref offers[i];
            string key = GetKey(offer.Input);
            string reason = string.Empty;
            if (!offer.CanDo)
            {
                reason = _game.Texts.Get(in offer.Needs);
            }

            slot.Show(key, _game.Texts.Get(in offer.Display), offer.CanDo && offer.InReach, reason, offer.Progress);
            ShowOdds(slot.Odds, offer.Check, thing);
        }

        Actions.SetPointing(true);
    }

    /// <summary>The last name of the kind's tag in capitals: <c>BELL</c> for <c>Thing.Bell</c>.</summary>
    private string GetKindName(Tag kind)
    {
        if (kind.IsNone)
        {
            return string.Empty;
        }

        string name = _game.Tags.GetName(kind);
        int dot = name.LastIndexOf('.');
        return name.Substring(dot + 1).ToUpperInvariant();
    }

    private void UpdateWays()
    {
        Entity player = _game.Player;
        if (_maps is null || player.IsNone)
        {
            Span<CompassMark> none = Span<CompassMark>.Empty;
            Compass.Update(false, 0, none);
            Waypoint.Minimap.Update(false, Vector3.Zero, 0, none);
            Waypoint.HideTracked();
            ShowCompass(false);
            return;
        }

        Vector3 place = _game.Transforms.GetWorldPosition(player);
        Quaternion rotation = _game.Transforms.GetWorldRotation(player);
        Vector3 facing = Vector3.Transform(Vector3.UnitZ, rotation);
        float heading = Maps.GetBearing(facing);
        Span<CompassMark> marks = _marks;
        int count = _maps.GetCompass(marks, facing);
        ReadOnlySpan<CompassMark> read = marks.Slice(0, count);
        Compass.Update(true, heading, read);
        ShowCompass(true);
        Waypoint.Minimap.Update(_maps.Map is not null, place, heading, read);
        UpdateTracked(read);
    }

    private void ShowCompass(bool shown)
    {
        if (shown == _compassShown)
        {
            return;
        }

        _compassShown = shown;
        CompassModel? part = null;
        if (shown)
        {
            part = Compass;
        }

        _kit.SetHudPart(HudPartType.Top, part);
    }

    private void UpdateTracked(ReadOnlySpan<CompassMark> marks)
    {
        for (int i = 0; i < marks.Length; i++)
        {
            if (!marks[i].Tracked)
            {
                continue;
            }

            string name = string.Empty;
            if (!marks[i].Marker.IsNone)
            {
                LocalizedText text = _maps!.GetName(marks[i].Marker);
                name = _game.Texts.Get(in text);
            }

            Waypoint.ShowTracked(name, marks[i].Distance);
            return;
        }

        Waypoint.HideTracked();
    }
}
