using System;
using System.Numerics;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Interface.UI;
using Straylight.Framework.Interface.UI.Menus;
using Straylight.Framework.Texts;
using Straylight.Kits.Interaction;
using Straylight.Kits.Interface;
using Straylight.Kits.Interface.Hud;
using Straylight.Kits.Interface.Title;
using Straylight.Kits.Inventory;
using Straylight.Kits.Map;
using Straylight.Samples.Courtyard.Interface.Hud;
using Straylight.Samples.Courtyard.Interface.Pages;

namespace Straylight.Samples.Courtyard.Interface;

/// <summary>
/// The courtyard's pages and HUD parts, pushed into the Interface kit's shell: the compass in the top strip, the minimap and the
/// waypoint at the top right, the offers of what the player points at in the action bar, and the ITEMS and MAP pages after GAME. Its
/// turn, after the kit's and paused or not, brings them up to date from the interactions and the maps; it makes nothing each frame.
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
    private readonly CompassMark[] _marks = new CompassMark[MaxMarks];
    private bool _compassShown;

    public CourtyardHud(Game game, InterfaceKit kit, Interactions? interactions, Inventories? inventories, Maps? maps)
        : base("courtyard hud")
    {
        _game = game;
        _kit = kit;
        _interactions = interactions;
        _maps = maps;
        RunsWhilePaused = true;
        if (game.UI is not null)
        {
            game.UI.Views.AddSource(typeof(CourtyardHud).Assembly, null);
        }

        Compass = new CompassModel(game.Texts);
        Waypoint = new WaypointPanel(game.Texts.Get(in CourtyardTexts.Tracked));
        Actions = new ActionsModel();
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
        }
    }

    public CompassModel Compass { get; }

    public WaypointPanel Waypoint { get; }

    public ActionsModel Actions { get; }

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

        UpdatePrompt();
        UpdateWays();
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
        string kind = string.Empty;
        if (!definition.Kind.IsNone)
        {
            string name = _game.Tags.GetName(definition.Kind);
            int dot = name.LastIndexOf('.');
            kind = name.Substring(dot + 1).ToUpperInvariant();
        }

        PromptModel prompt = Actions.Prompt;
        prompt.Show(_game.Texts.Get(in definition.Name), kind);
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
