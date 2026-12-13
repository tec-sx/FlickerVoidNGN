using System.Numerics;

using Arch.Core;

using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Interaction.Debugging;
using FlickerVoid.EngineLegacy.Interaction.Interactables;
using FlickerVoid.EngineLegacy.Platform.Input;
using FlickerVoid.EngineLegacy.Platform.Input.Gestures;
using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Interaction.Interactors;

/// <summary>Interactions under way: starting an offer, following its gesture, cancelling it and finishing it.</summary>
public sealed partial class InteractionSystem
{
    /// <summary>
    /// Cancels the interactor's interaction under way, if any, with the reason (an <c>Interaction.Cancel.*</c> tag, such as
    /// <c>Interaction.Cancel.Scripted</c>), which its <see cref="InteractionEndedEvent"/> carries.
    /// </summary>
    public void CancelInteraction(Entity interactor, Tag reason)
    {
        if (World.IsAlive(interactor) && World.TryGet(interactor, out InteractionCommit commit))
        {
            Finish(interactor, commit, InteractionEnd.Cancelled, reason);
        }
    }

    private void CancelInteraction(Entity interactor, InteractionEnd end)
    {
        if (World.IsAlive(interactor) && World.TryGet(interactor, out InteractionCommit commit))
        {
            Finish(interactor, commit, end);
        }
    }

    /// <summary>The interactable went away: an interaction with it ends, it leaves the focus, and the offers are shown again.</summary>
    private void HandleInteractableRemoved(Entity interactor, Entity removed)
    {
        if (World.TryGet(interactor, out InteractionCommit commit) && (commit.Target == removed || !IsInteractable(commit.Target)))
        {
            Finish(interactor, commit, InteractionEnd.Removed);
        }

        if (World.TryGet(interactor, out InteractorFocus focus) && focus.Target == removed)
        {
            World.Remove<InteractorFocus>(interactor);
            _events.Send(new FocusChangedEvent(interactor, Entity.Null) { Previous = removed });
        }

        RefreshOffers(interactor, force: true);
    }

    private void Push(in InteractionInput input)
    {
        Entity interactor = input.Interactor;
        if (!World.IsAlive(interactor))
        {
            return;
        }

        if (World.TryGet(interactor, out InteractionCommit commit))
        {
            commit.Gesture.Push(input.Input, input.Phase);
            return;
        }

        if (input.Phase == InputPhase.Pressed)
        {
            Debug.RecordInput(interactor, input.Input, _clock);
            Begin(interactor, input.Input);
        }
    }

    /// <summary>Starts the first hover or automatic offer that can be done, as both start from focus, without a key.</summary>
    private void BeginHover(Entity interactor, ActiveInteractor active)
    {
        if (active.State != InteractorState.Awake || World.Has<InteractionCommit>(interactor))
        {
            return;
        }

        foreach (OfferView offer in active.Offers)
        {
            if (offer.CanExecute && offer.Gesture.Mode is GestureMode.Hover or GestureMode.Automatic)
            {
                Begin(interactor, offer.Input);
                return;
            }
        }
    }

    private bool Begin(Entity interactor, Tag input)
    {
        if (!TryGetActive(interactor, out ActiveInteractor? interacting) || !TryGetFocus(interactor, out Entity target))
        {
            return false;
        }

        // The near band is worked out each step; a press can come before the first, such as a click on the frame a level loaded.
        bool targetNear = IsNearAny(target, in Interactors);
        UpdateBand(target, targetNear);
        bool interactorNear = IsNearAny(interactor, in Interactables);
        RefreshState(interactor, interacting, interactorNear);
        ActiveInteractable active = World.Get<ActiveInteractable>(target);
        bool suppressed = interacting.Suppressions.Count > 0;
        if (suppressed || interacting.State != InteractorState.Awake || !active.CanInteract || !active.Definition.Accepts(interacting.Kind) || !IsInReach(interactor, target))
        {
            return false;
        }

        int index = FindOffer(interactor, target, active, input);
        if (index < 0)
        {
            Debug.RecordOutcome(interactor, DebugOutcome.Disabled);
            return false;
        }

        InteractionOffer offer = active.Definition.Offers[index];
        GestureTracker gesture = new();
        gesture.Begin(input, offer.Gesture);
        gesture.Push(input, InputPhase.Pressed);
        World.Add(interactor, new InteractionCommit(target, index, input, offer.Action, gesture));
        SetState(interactor, interacting, InteractorState.Interacting);
        SetInteractableState(target, InteractableState.Interacting);
        _events.Send(new InteractionStartedEvent(interactor, target, offer.Action));
        Advance(interactor, 0);
        return true;
    }

    /// <summary>The heaviest offer for the input that can be done now, the first of equal weight; -1 when none can.</summary>
    private int FindOffer(Entity interactor, Entity target, in ActiveInteractable active, Tag input)
    {
        List<InteractionOffer> offers = active.Definition.Offers;
        int best = -1;
        for (int index = 0; index < offers.Count; index++)
        {
            InteractionOffer offer = offers[index];
            bool heavier = best < 0 || offer.Weight > offers[best].Weight;
            if (offer.IsValid && offer.Input == input && heavier && CanExecute(interactor, target, active, index))
            {
                best = index;
            }
        }

        return best;
    }

    private void Advance(Entity interactor, float seconds)
    {
        if (!World.TryGet(interactor, out InteractionCommit commit))
        {
            return;
        }

        InteractionEnd? cancel = FindCancel(interactor, commit);
        if (cancel is { } reason)
        {
            Finish(interactor, commit, reason);
            return;
        }

        GestureStatus status = commit.Gesture.Update(seconds);
        if (status == GestureStatus.Completed)
        {
            Finish(interactor, commit, InteractionEnd.Succeeded);
        }
        else if (status != GestureStatus.Running)
        {
            GestureMode mode = commit.Gesture.Active?.Mode ?? GestureMode.Press;
            InteractionEnd failure = GetFailure(mode);
            Finish(interactor, commit, failure);
        }
        else
        {
            float progress = commit.Gesture.Progress;
            Debug.RecordProgress(interactor, commit.Action, progress);
            _events.Send(new InteractionProgressEvent(interactor, commit.Target, commit.Action, progress));
        }
    }

    private static InteractionEnd GetFailure(GestureMode mode)
    {
        switch (mode)
        {
            case GestureMode.Hold:
                return InteractionEnd.Released;
            case GestureMode.Mash:
                return InteractionEnd.TimedOut;
            default:
                return InteractionEnd.Cancelled;
        }
    }

    private InteractionEnd? FindCancel(Entity interactor, in InteractionCommit commit)
    {
        if (TryGetActive(interactor, out ActiveInteractor? interacting) && interacting.Suppressions.Count > 0)
        {
            return InteractionEnd.Suppressed;
        }

        Entity target = commit.Target;
        if (!IsInteractable(target))
        {
            return InteractionEnd.Removed;
        }

        if (!TryGetFocus(interactor, out Entity focus) || focus != target)
        {
            return InteractionEnd.FocusLost;
        }

        if (!IsInReach(interactor, target))
        {
            return InteractionEnd.OutOfReach;
        }

        ActiveInteractable active = World.Get<ActiveInteractable>(target);
        if (active.State != InteractableState.Interacting || !CanExecute(interactor, target, active, commit.Offer))
        {
            return InteractionEnd.RequirementFailed;
        }

        return null;
    }

    /// <summary>Ends the interaction with the <c>Interaction.Cancel.*</c> reason of how it ended (none for a success).</summary>
    private void Finish(Entity interactor, InteractionCommit commit, InteractionEnd end)
    {
        Tag reason = InteractionEnds.ToReason(end);
        Finish(interactor, commit, end, reason);
    }

    private void Finish(Entity interactor, InteractionCommit commit, InteractionEnd end, Tag reason)
    {
        commit.Gesture.Reset();
        World.Remove<InteractionCommit>(interactor);
        if (TryGetActive(interactor, out ActiveInteractor? interacting) && interacting.State == InteractorState.Interacting)
        {
            SetState(interactor, interacting, InteractorState.Awake);
        }

        Entity target = commit.Target;
        bool succeeded = end == InteractionEnd.Succeeded;
        if (succeeded)
        {
            Debug.RecordOutcome(interactor, DebugOutcome.Succeeded);
        }

        Debug.RecordEnd(interactor);
        if (IsInteractable(target))
        {
            if (succeeded)
            {
                _events.Send(new InteractionActionEvent(interactor, target, commit.Action));
                UseUp(target, commit.Offer);
            }

            if (World.Get<ActiveInteractable>(target).State == InteractableState.Interacting)
            {
                SetInteractableState(target, InteractableState.Awake);
            }

            if (succeeded)
            {
                InteractionOffer offer = World.Get<ActiveInteractable>(target).Definition.Offers[commit.Offer];
                ConditionContext context = CreateContext(interactor, target);
                offer.Effects.Apply(context);
            }
        }

        _events.Send(new InteractionEndedEvent(interactor, target, commit.Action, end) { Reason = reason });
        RefreshOffers(interactor, force: true);
    }

    private bool CanExecute(Entity interactor, Entity target, in ActiveInteractable active, int index)
    {
        if (active.Uses[index] == 0)
        {
            return false;
        }

        InteractionOffer offer = active.Definition.Offers[index];
        ConditionContext context = CreateContext(interactor, target);
        return IsOfferAvailable(interactor, offer, context);
    }

    /// <summary>
    /// Whether the interactor can reach the target: an interactor that traces reaches half as far again as its trace, measured
    /// between where both stand; one focused by commands reaches its <see cref="Interactor.Reach"/> to the target's use point.
    /// </summary>
    private bool IsInReach(Entity interactor, Entity target)
    {
        if (!World.TryGet(interactor, out Transform from) || !World.Has<Transform>(target))
        {
            return true;
        }

        if (TryGetActive(interactor, out ActiveInteractor? active) && active.ActiveMode is not null && active.Tracing)
        {
            Transform at = World.Get<Transform>(target);
            float reach = active.Detection.TraceRange * 1.5f;
            return Vector3.DistanceSquared(from.Position, at.Position) <= reach * reach;
        }

        Interactor reaching = World.Get<Interactor>(interactor);
        Vector3 point = GetUsePoint(World, target);
        Vector3 offset = point - from.Position;
        if (offset.Y >= 0 && offset.Y <= reaching.Height)
        {
            offset.Y = 0;
        }

        return offset.Length() <= reaching.Reach;
    }

    /// <summary>
    /// What the entity is, as a kind of interactable: its <see cref="UsePoint.Kind"/> when it names one, else its definition's kind,
    /// read as activation reads it when it is not active (as in the editor's level); none for an entity that is not interactable.
    /// </summary>
    public Tag GetKind(Entity entity)
    {
        if (!World.IsAlive(entity))
        {
            return Tag.None;
        }

        if (World.TryGet(entity, out UsePoint use) && use.Kind.IsValid)
        {
            return use.Kind;
        }

        if (World.TryGet(entity, out ActiveInteractable active) && active.Definition is not null)
        {
            return active.Definition.Kind;
        }

        if (!World.TryGet(entity, out Interactable interactable) || interactable.Definition.Length == 0 || FindData() is not { } data)
        {
            return Tag.None;
        }

        try
        {
            InteractableDefinition definition = data.Load<InteractableDefinition>(interactable.Definition);
            return definition.Kind;
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException)
        {
            return Tag.None;
        }
    }

    /// <summary>Where the entity is used, in the world: its <see cref="UsePoint"/> when it has one, else where it stands.</summary>
    public static Vector3 GetUsePoint(World world, Entity target)
    {
        Transform transform = world.Get<Transform>(target);
        if (!world.TryGet(target, out UsePoint point))
        {
            return transform.Position;
        }

        Matrix4x4 toWorld = transform.ToMatrix();
        return Vector3.Transform(point.Offset, toWorld);
    }
}
