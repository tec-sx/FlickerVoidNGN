using System;
using System.Numerics;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Interface.Input;
using Straylight.Framework.Interface.UI;
using Straylight.Framework.Rules;
using Straylight.Kits.Interaction;
using Straylight.Kits.Interface.Hud;
using Straylight.Kits.Map;

namespace Straylight.Kits.Interface;

/// <summary>
/// The interface kit's turn, before the UI and paused or not: opens the hub on its keys while no menu is open, hides the HUD under a
/// menu, and brings the HUD up to date from the interactions, the maps and the notes. It makes nothing each frame.
/// </summary>
public sealed class InterfaceSystem : GameSystem
{
    public const int MaxMarks = 32;

    private readonly InterfaceKit _kit;
    private readonly Game _game;
    private readonly Interactions? _interactions;
    private readonly Maps? _maps;
    private readonly CompassMark[] _marks = new CompassMark[MaxMarks];
    private bool _openOnNextFrame;

    public InterfaceSystem(InterfaceKit kit, Game game, Interactions? interactions, Maps? maps)
        : base("interface kit")
    {
        _kit = kit;
        _game = game;
        _interactions = interactions;
        _maps = maps;
        RunsWhilePaused = true;
    }

    public override void Update(in FrameTime time)
    {
        UIManager? ui = _game.UI;
        HudModel? hud = _kit.Hud;
        if (ui is null || hud is null)
        {
            return;
        }

        bool menuOpen = ui.Menus.IsAnyOpen;
        ActionManager? input = _game.Input;
        if (!menuOpen && _openOnNextFrame)
        {
            _kit.OpenHub();
            menuOpen = true;
        }

        _openOnNextFrame = false;
        if (!menuOpen && input is not null)
        {
            if (input.WasPressed(_kit.HubInput))
            {
                _kit.OpenItems();
                menuOpen = true;
            }
            else if (input.WasPressed(_kit.BackInput))
            {
                // The menus read Back later in this frame, so a hub opened now would close at once.
                _openOnNextFrame = true;
            }
        }

        if (_kit.HudView is not null)
        {
            _kit.HudView.IsVisible = !menuOpen;
        }

        ui.Hud.IsVisible = !menuOpen;

        if (menuOpen)
        {
            return;
        }

        UpdatePrompt(hud.Actions);
        UpdateWays(hud);
        hud.Notifications.UpdateNotes();
    }

    private void UpdatePrompt(ActionsModel actions)
    {
        if (_interactions is null)
        {
            actions.SetPointing(false);
            return;
        }

        Entity player = _interactions.FindPlayer();
        Entity focus = _interactions.GetFocus(player);
        Entity thing = _interactions.FindInteractable(focus);
        int at;
        if (thing.IsNone || !_interactions.Interactables.Table.TryGetRow(thing, out at))
        {
            actions.SetPointing(false);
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

        PromptModel prompt = actions.Prompt;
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

        actions.SetPointing(true);
    }

    private void UpdateWays(HudModel hud)
    {
        Entity navigator = Entity.None;
        if (_maps is not null)
        {
            navigator = _maps.Navigator;
        }

        if (navigator.IsNone || !_game.Entities.IsAlive(navigator))
        {
            Span<CompassMark> none = Span<CompassMark>.Empty;
            hud.Compass.Update(false, 0, none);
            hud.Notifications.Minimap.Update(false, Vector3.Zero, 0, none);
            hud.Notifications.HideTracked();
            return;
        }

        Vector3 place = _game.Transforms.GetWorldPosition(navigator);
        Quaternion rotation = _game.Transforms.GetWorldRotation(navigator);
        Vector3 facing = Vector3.Transform(Vector3.UnitZ, rotation);
        float heading = Maps.GetBearing(facing);
        Span<CompassMark> marks = _marks;
        int count = _maps!.GetCompass(marks, facing);
        ReadOnlySpan<CompassMark> read = marks.Slice(0, count);
        hud.Compass.Update(true, heading, read);
        hud.Notifications.Minimap.Update(_maps.Map is not null, place, heading, read);
        UpdateTracked(hud.Notifications, read);
    }

    private void UpdateTracked(NotificationsModel notifications, ReadOnlySpan<CompassMark> marks)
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
                Framework.Texts.LocalizedText text = _maps!.GetName(marks[i].Marker);
                name = _game.Texts.Get(in text);
            }

            notifications.ShowTracked(name, marks[i].Distance);
            return;
        }

        notifications.HideTracked();
    }
}
