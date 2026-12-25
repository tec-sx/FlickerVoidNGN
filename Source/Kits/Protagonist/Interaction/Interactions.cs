using System;
using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Events;
using Straylight.Framework.Input;
using Straylight.Framework.Physics;
using Straylight.Framework.Physics.Layers;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;
using Straylight.Kits.Interaction.Interactables;
using Straylight.Kits.Interaction.Interactors;
using Straylight.Kits.Interaction.Locks;
using Straylight.Kits.Interaction.Toggles;

namespace Straylight.Kits.Interaction;

/// <summary>
/// The interactions of a game, ported from the Unreal FVInteractionSystem: each
/// interactor finds its focus (what the pointer is over, the nearest thing in front of it, or what a script names), shows that
/// thing's offers with what each needs, and does one when its input comes and its gesture ends: a press, a hold, a mash, resting
/// the focus on it, or at once. An offer asked for out of reach waits until the interactor comes near (point and click), and tells
/// it as an approach. One done by itself is not done again until the interactor leaves. Doing one uses it up, starts the thing's cooldown and applies its effects with the interactor as instigator.
/// </summary>
public sealed class Interactions
{
    /// <summary>How far past the reach an interaction under way holds before it ends out of reach.</summary>
    public const float ReachSlack = 0.25f;

    public readonly InteractableKind Interactables;
    public readonly InteractorKind Interactors;
    public readonly LockKind Locks;
    public readonly ToggleKind Toggles;
    public readonly EventList<InteractionEvent> Events;

    private readonly Game _game;
    private readonly Tag _defaultInput;
    private ActionManager? _input;

    public Interactions(Game game, Tag defaultInput, InteractableKind interactables, InteractorKind interactors, LockKind locks, ToggleKind toggles, EventList<InteractionEvent> events)
    {
        _game = game;
        _defaultInput = defaultInput;
        Interactables = interactables;
        Interactors = interactors;
        Locks = locks;
        Toggles = toggles;
        Events = events;
    }

    /// <summary>The input an offer that names none is done by.</summary>
    public Tag DefaultInput
    {
        get
        {
            return _defaultInput;
        }
    }

    /// <summary>The player's actions, which drive the interactor of <see cref="Game.Player"/>; null for none.</summary>
    public ActionManager? Input
    {
        get
        {
            return _input;
        }

        set
        {
            _input = value;
        }
    }

    public Entity GetFocus(Entity interactor)
    {
        int at;
        if (!Interactors.Table.TryGetRow(interactor, out at))
        {
            return Entity.None;
        }

        return Interactors.Table.Rows[at].Focus;
    }

    /// <summary>The offers the interactor's focus shows, as they stood after the last update.</summary>
    public ReadOnlySpan<OfferView> GetOffers(Entity interactor)
    {
        int at;
        if (!Interactors.Table.TryGetRow(interactor, out at))
        {
            return ReadOnlySpan<OfferView>.Empty;
        }

        ref Interactor row = ref Interactors.Table.Rows[at];
        ReadOnlySpan<OfferView> offers = row.Offers;
        return offers.Slice(0, row.OfferCount);
    }

    /// <summary>Whether the interactor is doing something, and with what.</summary>
    public bool IsInteracting(Entity interactor, out Entity target)
    {
        target = Entity.None;
        int at;
        if (!Interactors.Table.TryGetRow(interactor, out at))
        {
            return false;
        }

        Interactor row = Interactors.Table.Rows[at];
        target = row.Target;
        return row.IsInteracting;
    }

    /// <summary>Points an interactor at a thing (or at nothing), for one that finds its focus by script.</summary>
    public void SetFocus(Entity interactor, Entity target)
    {
        int at;
        if (Interactors.Table.TryGetRow(interactor, out at))
        {
            ChangeFocus(interactor, ref Interactors.Table.Rows[at], target);
        }
    }

    /// <summary>
    /// The input went down for the interactor: a press more of what is under way, else the offer of its focus for that input
    /// begins, or waits for the interactor to come near. False when nothing took it.
    /// </summary>
    public bool Press(Entity interactor, Tag input)
    {
        int at;
        if (!Interactors.Table.TryGetRow(interactor, out at))
        {
            return false;
        }

        ref Interactor row = ref Interactors.Table.Rows[at];
        if (row.IsInteracting)
        {
            if (row.Input != input)
            {
                return false;
            }

            row.Presses++;
            row.Held = true;
            row.Asked = false;
            return true;
        }

        if (row.Focus.IsNone)
        {
            return false;
        }

        return Begin(interactor, ref row, row.Focus, input, false);
    }

    /// <summary>The input came up for the interactor: a hold under way on it ends unless it was long enough.</summary>
    public void Release(Entity interactor, Tag input)
    {
        int at;
        if (!Interactors.Table.TryGetRow(interactor, out at))
        {
            return;
        }

        ref Interactor row = ref Interactors.Table.Rows[at];
        if (row.IsInteracting && row.Input == input)
        {
            row.Held = false;
        }
    }

    /// <summary>
    /// Asks the interactor to do the thing's offer for the input, now or once it comes near, a hold to its end unless
    /// <see cref="Release"/> is told; false when none can be done.
    /// </summary>
    public bool Request(Entity interactor, Entity target, Tag input)
    {
        int at;
        if (!Interactors.Table.TryGetRow(interactor, out at))
        {
            return false;
        }

        ref Interactor row = ref Interactors.Table.Rows[at];
        if (row.IsInteracting)
        {
            return false;
        }

        return Begin(interactor, ref row, target, input, true);
    }

    /// <summary>Stops what the interactor does or waits to do.</summary>
    public void Cancel(Entity interactor)
    {
        int at;
        if (!Interactors.Table.TryGetRow(interactor, out at))
        {
            return;
        }

        ref Interactor row = ref Interactors.Table.Rows[at];
        row.PendingTarget = Entity.None;
        if (row.IsInteracting)
        {
            Finish(interactor, ref row, InteractionEndType.Cancelled);
        }
    }

    /// <summary>One frame: cooldowns run down, each interactor finds its focus, reads its input, begins and goes on with what it does.</summary>
    public void Update(float seconds)
    {
        Span<Interactable> things = Interactables.Table.Rows;
        for (int i = 0; i < things.Length; i++)
        {
            float left = things[i].CooldownLeft - seconds;
            things[i].CooldownLeft = MathF.Max(0, left);
            if (!things[i].User.IsNone)
            {
                LetGoOfLeft(Interactables.Table.Entities[i], ref things[i]);
            }
        }

        for (int i = 0; i < Interactors.Table.Count; i++)
        {
            Entity interactor = Interactors.Table.Entities[i];
            if (!_game.Entities.IsAlive(interactor))
            {
                continue;
            }

            UpdateInteractor(interactor, i, seconds);
        }
    }

    /// <summary>Tells the end of what an interactor did that is gone since, and frees the thing.</summary>
    private void LetGoOfLeft(Entity target, ref Interactable thing)
    {
        if (IsUsing(thing.User, target))
        {
            return;
        }

        Tag action = thing.Definition.Offers[thing.UsedOffer].Action;
        Tell(InteractionEventType.Ended, thing.User, target, action, InteractionEndType.Removed);
        thing.User = Entity.None;
    }

    private bool IsUsing(Entity interactor, Entity target)
    {
        int at;
        if (!_game.Entities.IsAlive(interactor) || !Interactors.Table.TryGetRow(interactor, out at))
        {
            return false;
        }

        return Interactors.Table.Rows[at].IsInteracting && Interactors.Table.Rows[at].Target == target;
    }

    private void UpdateInteractor(Entity interactor, int at, float seconds)
    {
        ref Interactor row = ref Interactors.Table.Rows[at];
        Entity focus = FindFocus(interactor, ref row);
        ChangeFocus(interactor, ref row, focus);
        ForgetDone(interactor, ref row);
        if (interactor == _game.Player && _input is not null)
        {
            ReadInput(interactor, at);
        }

        row = ref Interactors.Table.Rows[at];
        if (!row.IsInteracting && !row.PendingTarget.IsNone)
        {
            Entity pending = row.PendingTarget;
            if (!_game.Entities.IsAlive(pending) || !Interactables.Table.Has(pending))
            {
                row.PendingTarget = Entity.None;
            }
            else if (IsInReach(interactor, ref row, pending, 0))
            {
                row.PendingTarget = Entity.None;
                Begin(interactor, ref row, pending, row.PendingInput, true);
            }
        }

        row = ref Interactors.Table.Rows[at];
        if (!row.IsInteracting && row.PendingTarget.IsNone && !row.Focus.IsNone)
        {
            BeginByItself(interactor, ref row);
        }

        row = ref Interactors.Table.Rows[at];
        if (row.IsInteracting)
        {
            Advance(interactor, ref row, seconds);
        }

        row = ref Interactors.Table.Rows[at];
        RefreshOffers(interactor, ref row);
    }

    private void ReadInput(Entity interactor, int at)
    {
        ActionManager input = _input!;
        ref Interactor row = ref Interactors.Table.Rows[at];
        if (row.IsInteracting)
        {
            Tag held = row.Input;
            if (input.WasPressed(held))
            {
                Press(interactor, held);
            }

            if (!row.Asked && !input.IsDown(held))
            {
                Release(interactor, held);
            }

            return;
        }

        int focus;
        if (!Interactables.Table.TryGetRow(row.Focus, out focus))
        {
            return;
        }

        InteractionOffer[] offers = Interactables.Table.Rows[focus].Definition.Offers;
        int count = Math.Min(offers.Length, InteractableDefinition.MaxOffers);
        for (int i = 0; i < count; i++)
        {
            Tag tag = GetInput(offers[i]);
            if (input.WasPressed(tag) && Press(interactor, tag))
            {
                return;
            }
        }
    }

    private Entity FindFocus(Entity interactor, ref Interactor row)
    {
        if (row.Mode == FocusModeType.Script)
        {
            if (!row.Focus.IsNone && !_game.Entities.IsAlive(row.Focus))
            {
                return Entity.None;
            }

            return row.Focus;
        }

        if (row.Mode == FocusModeType.Pointer)
        {
            if (_input is null)
            {
                return Entity.None;
            }

            Entity hovered = _input.Pointer.Hovered;
            return FindInteractable(hovered);
        }

        return FindNearest(interactor, ref row);
    }

    /// <summary>The interactable the entity is, or is a part of (a door's handle), walking up its parents; none when neither.</summary>
    public Entity FindInteractable(Entity entity)
    {
        Entity at = entity;
        while (!at.IsNone)
        {
            if (Interactables.Table.Has(at))
            {
                return at;
            }

            at = _game.Transforms.GetParent(at);
        }

        return Entity.None;
    }

    private Entity FindNearest(Entity interactor, ref Interactor row)
    {
        InteractorDefinition definition = row.Definition;
        Vector3 place = _game.Transforms.GetWorldPosition(interactor);
        Quaternion turn = _game.Transforms.GetWorldRotation(interactor);
        Vector3 forward = Vector3.Transform(Vector3.UnitZ, turn);
        forward.Y = 0;
        float cosine = MathF.Cos(definition.Angle * (MathF.PI / 180f));
        Entity best = Entity.None;
        float bestScore = float.MaxValue;
        Span<Interactable> things = Interactables.Table.Rows;
        ReadOnlySpan<Entity> entities = Interactables.Table.Entities;
        for (int i = 0; i < things.Length; i++)
        {
            Entity thing = entities[i];
            if (thing == interactor || !things[i].Enabled || !Accepts(things[i].Definition, definition))
            {
                continue;
            }

            Vector3 to = _game.Physics.GetNearestPoint(thing, place) - place;
            if (MathF.Abs(to.Y) > definition.HeightReach)
            {
                continue;
            }

            to.Y = 0;
            float distance = to.Length();
            if (distance > definition.Range)
            {
                continue;
            }

            float facing = 1;
            if (distance > 0.001f && forward.LengthSquared() > 0.000001f)
            {
                Vector3 way = to / distance;
                Vector3 ahead = Vector3.Normalize(forward);
                facing = Vector3.Dot(way, ahead);
            }

            if (facing < cosine)
            {
                continue;
            }

            float score = distance * (2 - facing);
            if (score < bestScore && !IsHidden(interactor, definition, thing, things[i].Definition))
            {
                best = thing;
                bestScore = score;
            }
        }

        return best;
    }

    private bool IsHidden(Entity interactor, InteractorDefinition definition, Entity thing, InteractableDefinition thingDefinition)
    {
        if (!thingDefinition.Occluded)
        {
            return false;
        }

        Vector3 eye = _game.Transforms.GetWorldPosition(interactor);
        eye.Y += definition.EyeHeight;
        Vector3 point = _game.Transforms.GetWorldPosition(thing);
        point.Y += thingDefinition.Height;
        Vector3 to = point - eye;
        float distance = to.Length();
        if (distance < 0.001f)
        {
            return false;
        }

        Ray ray = new Ray(eye, to / distance);
        RayHit hit;
        LayerMask walls = LayerMask.Of(PhysicsLayerType.Static);
        if (!_game.Physics.Raycast(in ray, distance, walls, out hit))
        {
            return false;
        }

        Entity found = FindInteractable(hit.Entity);
        return found != thing && hit.Distance < distance - 0.05f;
    }

    private void ChangeFocus(Entity interactor, ref Interactor row, Entity focus)
    {
        if (row.Focus == focus)
        {
            return;
        }

        Entity previous = row.Focus;
        row.Focus = focus;
        if (!previous.IsNone)
        {
            Tell(InteractionEventType.Unfocused, interactor, previous, default, InteractionEndType.None);
        }

        if (!focus.IsNone)
        {
            Tell(InteractionEventType.Focused, interactor, focus, default, InteractionEndType.None);
        }
    }

    private void RefreshOffers(Entity interactor, ref Interactor row)
    {
        row.OfferCount = 0;
        Entity target = row.Focus;
        int at;
        if (target.IsNone || !Interactables.Table.TryGetRow(target, out at))
        {
            return;
        }

        Interactable thing = Interactables.Table.Rows[at];
        if (!thing.Enabled || !Accepts(thing.Definition, row.Definition))
        {
            return;
        }

        RuleContext context = CreateContext(interactor, target);
        bool inReach = IsInReach(interactor, ref row, target, 0);
        InteractionOffer[] offers = thing.Definition.Offers;
        int count = Math.Min(offers.Length, InteractableDefinition.MaxOffers);
        for (int i = 0; i < count; i++)
        {
            InteractionOffer offer = offers[i];
            LocalizedText needs;
            bool canTry = offer.CanTry(in context, _game.Rules.Checks, out needs);
            if (!canTry && offer.HideWhenFailed)
            {
                continue;
            }

            ref OfferView view = ref row.Offers[row.OfferCount];
            view.Index = i;
            view.Input = GetInput(offer);
            view.Action = offer.Action;
            view.Display = offer.Display;
            view.Gesture = offer.Gesture;
            view.InReach = inReach;
            view.Needs = needs;
            view.Check = offer.Check;
            view.CanDo = canTry && IsFree(interactor, ref row, target, in thing, i);
            view.Progress = 0;
            if (row.IsInteracting && row.Target == target && row.Offer == i)
            {
                view.Progress = GetProgress(ref row, offer);
            }

            row.OfferCount++;
        }
    }

    private static float GetProgress(ref Interactor row, InteractionOffer offer)
    {
        if (offer.Gesture == GestureType.Mash)
        {
            return MathF.Min(1, row.Presses / (float)Math.Max(1, offer.Presses));
        }

        if (offer.Gesture == GestureType.Hold || offer.Gesture == GestureType.Hover)
        {
            return MathF.Min(1, row.Time / MathF.Max(0.0001f, offer.Seconds));
        }

        return 0;
    }

    private Tag GetInput(InteractionOffer offer)
    {
        if (offer.Input.IsNone)
        {
            return _defaultInput;
        }

        return offer.Input;
    }

    private static bool Accepts(InteractableDefinition thing, InteractorDefinition interactor, TagRegistry tags)
    {
        Tag[] accepts = thing.Accepts;
        if (accepts.Length == 0)
        {
            return true;
        }

        for (int i = 0; i < accepts.Length; i++)
        {
            if (tags.IsA(interactor.Kind, accepts[i]))
            {
                return true;
            }
        }

        return false;
    }

    private bool Accepts(InteractableDefinition thing, InteractorDefinition interactor)
    {
        return Accepts(thing, interactor, _game.Tags);
    }

    /// <summary>Uses left, no cooldown, nobody else at it, and the action not blocked for the interactor; conditions apart.</summary>
    private bool IsFree(Entity interactor, ref Interactor row, Entity target, in Interactable thing, int offer)
    {
        if (thing.Uses[offer] == 0 || thing.CooldownLeft > 0)
        {
            return false;
        }

        bool mine = row.IsInteracting && row.Target == target;
        if (!mine && !thing.User.IsNone && IsUsing(thing.User, target))
        {
            return false;
        }

        Tag action = thing.Definition.Offers[offer].Action;
        Tag[] blocked = row.Definition.BlockedActions;
        for (int i = 0; i < blocked.Length; i++)
        {
            if (!action.IsNone && _game.Tags.IsA(action, blocked[i]))
            {
                return false;
            }
        }

        return true;
    }

    private bool CanDo(Entity interactor, ref Interactor row, Entity target, in Interactable thing, int offer)
    {
        if (!thing.Enabled || !Accepts(thing.Definition, row.Definition) || !IsFree(interactor, ref row, target, in thing, offer))
        {
            return false;
        }

        RuleContext context = CreateContext(interactor, target);
        LocalizedText needs;
        return thing.Definition.Offers[offer].CanTry(in context, _game.Rules.Checks, out needs);
    }

    /// <summary>Whether the thing is near enough and not a floor above or below, by the point of its body nearest to the interactor.</summary>
    private bool IsInReach(Entity interactor, ref Interactor row, Entity target, float slack)
    {
        int at;
        if (!Interactables.Table.TryGetRow(target, out at))
        {
            return false;
        }

        float reach = Interactables.Table.Rows[at].Definition.Reach;
        if (reach <= 0)
        {
            reach = row.Definition.Reach;
        }

        Vector3 place = _game.Transforms.GetWorldPosition(interactor);
        Vector3 to = _game.Physics.GetNearestPoint(target, place) - place;
        if (MathF.Abs(to.Y) > row.Definition.HeightReach)
        {
            return false;
        }

        to.Y = 0;
        return to.Length() <= reach + slack;
    }

    private bool Begin(Entity interactor, ref Interactor row, Entity target, Tag input, bool asked)
    {
        int at;
        if (!Interactables.Table.TryGetRow(target, out at))
        {
            return false;
        }

        Interactable thing = Interactables.Table.Rows[at];
        InteractionOffer[] offers = thing.Definition.Offers;
        int count = Math.Min(offers.Length, InteractableDefinition.MaxOffers);
        int best = -1;
        for (int i = 0; i < count; i++)
        {
            InteractionOffer offer = offers[i];
            bool heavier = best < 0 || offer.Weight > offers[best].Weight;
            if (GetInput(offer) == input && heavier && CanDo(interactor, ref row, target, in thing, i))
            {
                best = i;
            }
        }

        if (best < 0)
        {
            return false;
        }

        if (!IsInReach(interactor, ref row, target, 0))
        {
            row.PendingTarget = target;
            row.PendingInput = input;
            Tell(InteractionEventType.Approach, interactor, target, offers[best].Action, InteractionEndType.None);
            return true;
        }

        Start(interactor, ref row, target, at, best, input, true);
        row.Asked = asked;
        return true;
    }

    /// <summary>Lets what the interactor did here be done by itself again once it left the thing's reach, or its focus for a hover.</summary>
    private void ForgetDone(Entity interactor, ref Interactor row)
    {
        if (row.Done.IsNone)
        {
            return;
        }

        int at;
        if (!IsInReach(interactor, ref row, row.Done, ReachSlack) || !Interactables.Table.TryGetRow(row.Done, out at))
        {
            row.Done = Entity.None;
            row.DoneOffers = 0;
            return;
        }

        if (row.Focus == row.Done)
        {
            return;
        }

        InteractionOffer[] offers = Interactables.Table.Rows[at].Definition.Offers;
        int count = Math.Min(offers.Length, InteractableDefinition.MaxOffers);
        for (int i = 0; i < count; i++)
        {
            if (offers[i].Gesture == GestureType.Hover)
            {
                row.DoneOffers &= ~(1 << i);
            }
        }
    }

    private void BeginByItself(Entity interactor, ref Interactor row)
    {
        Entity target = row.Focus;
        int at;
        if (!Interactables.Table.TryGetRow(target, out at) || !IsInReach(interactor, ref row, target, 0))
        {
            return;
        }

        Interactable thing = Interactables.Table.Rows[at];
        InteractionOffer[] offers = thing.Definition.Offers;
        int count = Math.Min(offers.Length, InteractableDefinition.MaxOffers);
        for (int i = 0; i < count; i++)
        {
            GestureType gesture = offers[i].Gesture;
            bool byItself = gesture == GestureType.Hover || gesture == GestureType.Automatic;
            bool done = row.Done == target && (row.DoneOffers & (1 << i)) != 0;
            if (!byItself || done || !CanDo(interactor, ref row, target, in thing, i))
            {
                continue;
            }

            Start(interactor, ref row, target, at, i, GetInput(offers[i]), false);
            return;
        }
    }

    private void Start(Entity interactor, ref Interactor row, Entity target, int at, int offer, Tag input, bool pressed)
    {
        InteractionOffer chosen = Interactables.Table.Rows[at].Definition.Offers[offer];
        Interactables.Table.Rows[at].User = interactor;
        Interactables.Table.Rows[at].UsedOffer = offer;
        row.PendingTarget = Entity.None;
        row.Target = target;
        row.Offer = offer;
        row.Input = input;
        row.Action = chosen.Action;
        row.Time = 0;
        row.Presses = 0;
        row.Held = pressed;
        row.Asked = false;
        if (pressed)
        {
            row.Presses = 1;
        }

        Tell(InteractionEventType.Started, interactor, target, chosen.Action, InteractionEndType.None);
    }

    private void Advance(Entity interactor, ref Interactor row, float seconds)
    {
        Entity target = row.Target;
        int at;
        if (!_game.Entities.IsAlive(target) || !Interactables.Table.TryGetRow(target, out at))
        {
            Finish(interactor, ref row, InteractionEndType.Removed);
            return;
        }

        Interactable thing = Interactables.Table.Rows[at];
        if (!IsInReach(interactor, ref row, target, ReachSlack))
        {
            Finish(interactor, ref row, InteractionEndType.OutOfReach);
            return;
        }

        if (!CanDo(interactor, ref row, target, in thing, row.Offer))
        {
            Finish(interactor, ref row, InteractionEndType.RequirementFailed);
            return;
        }

        InteractionOffer offer = thing.Definition.Offers[row.Offer];
        row.Time += seconds;
        switch (offer.Gesture)
        {
            case GestureType.Hold:
                if (row.Time >= offer.Seconds)
                {
                    Finish(interactor, ref row, InteractionEndType.Succeeded);
                }
                else if (!row.Held)
                {
                    Finish(interactor, ref row, InteractionEndType.Released);
                }

                break;
            case GestureType.Mash:
                if (row.Presses >= offer.Presses)
                {
                    Finish(interactor, ref row, InteractionEndType.Succeeded);
                }
                else if (row.Time > offer.Seconds)
                {
                    Finish(interactor, ref row, InteractionEndType.TimedOut);
                }

                break;
            case GestureType.Hover:
                if (row.Focus != target)
                {
                    Finish(interactor, ref row, InteractionEndType.FocusLost);
                }
                else if (row.Time >= offer.Seconds)
                {
                    Finish(interactor, ref row, InteractionEndType.Succeeded);
                }

                break;
            default:
                Finish(interactor, ref row, InteractionEndType.Succeeded);
                break;
        }
    }

    /// <summary>Ends what the interactor does; one done to its end uses the offer, starts the cooldown, and then its check, if any, says which of its effects follow.</summary>
    private void Finish(Entity interactor, ref Interactor row, InteractionEndType end)
    {
        Entity target = row.Target;
        int offer = row.Offer;
        Tag action = row.Action;
        row.Offer = -1;
        row.Target = Entity.None;
        row.Held = false;
        row.Presses = 0;
        row.Time = 0;
        InteractionOffer? done = null;
        int at;
        if (Interactables.Table.TryGetRow(target, out at))
        {
            ref Interactable thing = ref Interactables.Table.Rows[at];
            thing.User = Entity.None;
            if (end == InteractionEndType.Succeeded)
            {
                if (row.Done != target)
                {
                    row.Done = target;
                    row.DoneOffers = 0;
                }

                row.DoneOffers |= 1 << offer;
                if (thing.Uses[offer] > 0)
                {
                    thing.Uses[offer]--;
                }

                thing.CooldownLeft = thing.Definition.Cooldown;
                done = thing.Definition.Offers[offer];
            }
        }

        if (done is not null)
        {
            end = Apply(done, interactor, target, action);
        }

        Tell(InteractionEventType.Ended, interactor, target, action, end);
    }

    private InteractionEndType Apply(InteractionOffer offer, Entity interactor, Entity target, Tag action)
    {
        RuleContext context = CreateContext(interactor, target);
        if (!offer.Check.IsNone && offer.Try(in context, _game.Rules.Checks) != RequirementOutcomeType.Passed)
        {
            offer.FailedEffects.Apply(in context);
            return InteractionEndType.RequirementFailed;
        }

        Tell(InteractionEventType.Succeeded, interactor, target, action, InteractionEndType.Succeeded);
        offer.Effects.Apply(in context);
        return InteractionEndType.Succeeded;
    }

    private RuleContext CreateContext(Entity interactor, Entity target)
    {
        return new RuleContext(interactor, target, _game.Facts, _game.EntityTags, _game.Entities);
    }

    private void Tell(InteractionEventType type, Entity interactor, Entity target, Tag action, InteractionEndType end)
    {
        InteractionEvent item = new InteractionEvent();
        item.Type = type;
        item.Interactor = interactor;
        item.Target = target;
        item.Action = action;
        item.End = end;
        Events.Add(in item);
    }
}
