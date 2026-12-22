using System;
using System.Numerics;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Interface.UI;
using Straylight.Framework.Interface.UI.Menus;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;
using Straylight.Kits.Dialogue;
using Straylight.Kits.Interaction;
using Straylight.Kits.Interaction.Interactables;
using Straylight.Kits.Interface;
using Straylight.Kits.Interface.Hud;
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
/// and the tracked quest's next step at the top right, the offers of what the player points at in the action bar (the conversation in
/// its place while one goes on), and the ITEMS and MAP pages after GAME, the MAP page with the quests. Its turn, after the kit's and
/// paused or not, brings them up to date from the interactions, the maps, the conversation and the quests; it makes nothing each frame.
/// </summary>
public sealed class CourtyardHud : GameSystem
{
    public const int MaxMarks = 32;

    public static readonly LocalizedText ItemsPage = new LocalizedText("Interface.Page.Items", "ITEMS", "The page of what is carried.");
    public static readonly LocalizedText MapPage = new LocalizedText("Interface.Page.Map", "MAP", "The page of the map.");

    private readonly Game _game;
    private readonly InterfaceKit _kit;
    private readonly Interactions? _interactions;
    private readonly Maps? _maps;
    private readonly Conversations? _conversations;
    private readonly Kits.Story.Quests? _quests;
    private readonly string[] _choiceKeys = new string[ChoiceNode.MaxOptions];
    private readonly CompassMark[] _marks = new CompassMark[MaxMarks];
    private bool _compassShown;
    private bool _talking;
    private long _questsSeen;
    private InteractableDefinition? _pointed;
    private string _pointedKind = string.Empty;

    public CourtyardHud(Game game, InterfaceKit kit, Interactions? interactions, Inventories? inventories, Maps? maps, Conversations? conversations,
        Kits.Story.Quests? quests)
        : base("courtyard hud")
    {
        _game = game;
        _kit = kit;
        _interactions = interactions;
        _maps = maps;
        _conversations = conversations;
        _quests = quests;
        RunsWhilePaused = true;
        if (game.UI is not null)
        {
            game.UI.Views.AddSource(typeof(CourtyardHud).Assembly, null);
        }

        Compass = new CompassModel(game.Texts);
        Waypoint = new WaypointPanel(game.Texts.Get(in CourtyardTexts.Tracked));
        Actions = new ActionsModel();
        Conversation = new ConversationPanel();
        SetHints(game);
        kit.AddTemplates("Views/CourtyardTemplates.xaml");
        kit.SetHudPart(HudPartType.TopRight, Waypoint);
        kit.SetHudPart(HudPartType.Bottom, Actions);
        if (inventories is not null)
        {
            Items = new ItemsContent(game, inventories, interactions);
            ItemsNode = kit.AddHubPage(ItemsPage, Items);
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
    }

    private void SetHints(Game game)
    {
        for (int i = 0; i < _choiceKeys.Length; i++)
        {
            _choiceKeys[i] = string.Empty;
        }

        if (game.Input is null)
        {
            return;
        }

        for (int i = 0; i < _choiceKeys.Length; i++)
        {
            Tag choose = game.Tags.Declare(DialogueKit.ChooseActions[i]);
            _choiceKeys[i] = game.Input.Hints.Get(choose);
        }

        Tag accept = game.Tags.Declare(DialogueKit.AcceptAction);
        Tag back = game.Tags.Declare(DialogueKit.BackAction);
        Conversation.ContinueHint.Show(game.Input.Hints.Get(accept), CourtyardTexts.Continue);
        Conversation.LeaveHint.Show(game.Input.Hints.Get(back), CourtyardTexts.Leave);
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
            string reason = string.Empty;
            if (!choice.IsAvailable && !choice.Reason.IsEmpty)
            {
                reason = _game.Texts.Get(in choice.Reason);
            }

            slot.Show(_choiceKeys[i], _game.Texts.Get(in choice.Text), choice.IsAvailable, reason);
        }

        Conversation.SetHasChoices(choices.Length > 0);
    }

    /// <summary>The tracked quest's next step, read again at the start and as facts change.</summary>
    private void UpdateQuest()
    {
        if (_quests is null)
        {
            return;
        }

        if (_interactions is not null)
        {
            _quests.Player = _interactions.FindPlayer();
        }

        long number = _game.RuleChanges.Number;
        if (number == _questsSeen)
        {
            return;
        }

        _questsSeen = number;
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
        if (_interactions is null)
        {
            Actions.SetPointing(false);
            return;
        }

        Entity player = _interactions.FindPlayer();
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
        prompt.Show(_game.Texts.Get(in definition.Name), _pointedKind);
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
            string key = string.Empty;
            if (_game.Input is not null)
            {
                key = _game.Input.Hints.Get(offer.Input);
            }

            string reason = string.Empty;
            if (!offer.CanDo)
            {
                reason = _game.Texts.Get(in offer.Needs);
            }

            slot.Show(key, _game.Texts.Get(in offer.Display), offer.CanDo && offer.InReach, reason, offer.Progress);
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
        Entity navigator = Entity.None;
        if (_maps is not null)
        {
            navigator = _maps.Navigator;
        }

        if (navigator.IsNone || !_game.Entities.IsAlive(navigator))
        {
            Span<CompassMark> none = Span<CompassMark>.Empty;
            Compass.Update(false, 0, none);
            Waypoint.Minimap.Update(false, Vector3.Zero, 0, none);
            Waypoint.HideTracked();
            ShowCompass(false);
            return;
        }

        Vector3 place = _game.Transforms.GetWorldPosition(navigator);
        Quaternion rotation = _game.Transforms.GetWorldRotation(navigator);
        Vector3 facing = Vector3.Transform(Vector3.UnitZ, rotation);
        float heading = Maps.GetBearing(facing);
        Span<CompassMark> marks = _marks;
        int count = _maps!.GetCompass(marks, facing);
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
