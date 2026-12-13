using System.Numerics;

using Arch.Core;

using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Interaction.Interactables;
using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Data;
using FlickerVoid.EngineLegacy.Runtime.Entities;

namespace FlickerVoid.EngineLegacy.Interaction.Interactors;

/// <summary>The interactables' side: their definitions, states and the rules between them, the near band, cooldowns, suppression and dependencies.</summary>
public sealed partial class InteractionSystem
{
    /// <summary>The reason an interactable is suppressed while an interactable listing it in its dependencies is not completed.</summary>
    public static readonly Tag DependencySuppression = new("Interaction.Suppression.Dependency");

    /// <summary>The state of an interactable, or <see cref="InteractableState.Idle"/> for an entity that is not one.</summary>
    public InteractableState GetInteractableState(Entity interactable)
    {
        if (!IsInteractable(interactable))
        {
            return InteractableState.Idle;
        }

        return World.Get<ActiveInteractable>(interactable).State;
    }

    /// <summary>Suppresses the interactor or interactable for the reason (<c>Interaction.Suppression.*</c>), such as a cutscene; it stays so until every reason is removed.</summary>
    public void AddSuppression(Entity entity, Tag reason)
    {
        if (!reason.IsValid || !World.IsAlive(entity))
        {
            return;
        }

        if (World.TryGet(entity, out ActiveInteractor? interactor) && interactor is not null)
        {
            SuppressInteractor(entity, interactor, reason);
        }

        if (World.Has<ActiveInteractable>(entity))
        {
            SuppressInteractable(entity, reason);
        }
    }

    /// <summary>Takes a reason off the interactor or interactable; with none left it wakes, or idles while nothing is near.</summary>
    public void RemoveSuppression(Entity entity, Tag reason)
    {
        if (!World.IsAlive(entity))
        {
            return;
        }

        if (World.TryGet(entity, out ActiveInteractor? interactor) && interactor is not null)
        {
            UnsuppressInteractor(entity, interactor, reason);
        }

        if (World.Has<ActiveInteractable>(entity))
        {
            UnsuppressInteractable(entity, reason);
        }
    }

    private void SuppressInteractable(Entity entity, Tag reason)
    {
        ref ActiveInteractable active = ref World.Get<ActiveInteractable>(entity);
        if (active.Suppressions.Contains(reason))
        {
            return;
        }

        active.Suppressions.Add(reason);
        active.Cooldown = 0;
        SetInteractableState(entity, InteractableState.Suppressed);
    }

    private void UnsuppressInteractable(Entity entity, Tag reason)
    {
        ref ActiveInteractable active = ref World.Get<ActiveInteractable>(entity);
        if (!active.Suppressions.Remove(reason) || active.Suppressions.Count > 0 || active.State != InteractableState.Suppressed)
        {
            return;
        }

        InteractableState state = InteractableState.Idle;
        if (IsNearAny(entity, in Interactors))
        {
            state = InteractableState.Awake;
        }

        SetInteractableState(entity, state);
    }

    /// <summary>
    /// Moves the interactable to the state if <see cref="InteractableStates.IsTransitionAllowed"/> lets it, gives its entity the
    /// state's tag in place of the old one's, and suppresses or frees the interactables that depend on it.
    /// </summary>
    private bool SetInteractableState(Entity entity, InteractableState state)
    {
        ref ActiveInteractable active = ref World.Get<ActiveInteractable>(entity);
        InteractableState previous = active.State;
        if (!InteractableStates.IsTransitionAllowed(previous, state))
        {
            return false;
        }

        active.State = state;
        Tag oldTag = InteractableStates.ToTag(previous);
        Tag newTag = InteractableStates.ToTag(state);
        GrantedTags.Replace(World, entity, [oldTag], [newTag]);
        _events.Send(new InteractableStateChangedEvent(entity, state, previous));
        ProcessDependencies(entity);
        return true;
    }

    /// <summary>Keeps the interactable's dependencies suppressed until it and every other interactable listing them are completed.</summary>
    private void ProcessDependencies(Entity entity)
    {
        if (!World.TryGet(entity, out Interactable interactable) || !World.TryGet(entity, out ActiveInteractable active))
        {
            return;
        }

        bool completed = active.State == InteractableState.Completed;
        foreach (string name in interactable.Dependencies)
        {
            Entity dependency = FindNamed(name);
            if (!IsInteractable(dependency))
            {
                continue;
            }

            if (!completed)
            {
                SuppressInteractable(dependency, DependencySuppression);
            }
            else if (!IsListedByAnIncomplete(name, entity))
            {
                UnsuppressInteractable(dependency, DependencySuppression);
            }
        }
    }

    /// <summary>Whether an active interactable other than <paramref name="except"/> lists the name in its dependencies and is not completed.</summary>
    private bool IsListedByAnIncomplete(string name, Entity except)
    {
        bool listed = false;
        World.Query(in Interactables, (Entity other, ref ActiveInteractable active) =>
        {
            if (listed || other == except || active.State == InteractableState.Completed)
            {
                return;
            }

            listed = World.TryGet(other, out Interactable interactable) && interactable.Dependencies.Contains(name);
        });
        return listed;
    }

    /// <summary>
    /// Works out once for the step which interactables and interactors are near each other (<see cref="_interactors"/> holds this
    /// step's interactors), wakes the interactables an interactor is near and idles the rest, and rests those cooling down.
    /// </summary>
    private void UpdateInteractables(float seconds)
    {
        _interactorPlaces.Clear();
        foreach (Entity interactor in _interactors)
        {
            Vector3? place = FindPlace(interactor);
            _interactorPlaces.Add(place);
        }

        _nearInteractors.Clear();
        _interactables.Clear();
        World.Query(in Interactables, (Entity entity) => _interactables.Add(entity));
        foreach (Entity entity in _interactables)
        {
            Vector3? at = FindPlace(entity);
            bool near = false;
            for (int index = 0; index < _interactors.Count; index++)
            {
                if (AreNear(_interactorPlaces[index], at))
                {
                    near = true;
                    _nearInteractors.Add(_interactors[index]);
                }
            }

            UpdateBand(entity, near);
            Rest(entity, seconds);
        }
    }

    /// <summary>Activates an idle interactable when an interactor comes near and deactivates it when none is.</summary>
    private void UpdateBand(Entity entity, bool near)
    {
        ActiveInteractable active = World.Get<ActiveInteractable>(entity);
        if (near)
        {
            if (active.State == InteractableState.Idle)
            {
                InteractableState state = InteractableState.Awake;
                if (active.Suppressions.Count > 0)
                {
                    state = InteractableState.Suppressed;
                }

                SetInteractableState(entity, state);
            }

            return;
        }

        if (active.State is InteractableState.Idle or InteractableState.Completed or InteractableState.Suppressed)
        {
            return;
        }

        World.Get<ActiveInteractable>(entity).Cooldown = 0;
        SetInteractableState(entity, InteractableState.Idle);
        if (active.Interactor != Entity.Null)
        {
            RefreshOffers(active.Interactor, force: true);
        }
    }

    private void Rest(Entity entity, float seconds)
    {
        ref ActiveInteractable active = ref World.Get<ActiveInteractable>(entity);
        if (active.State != InteractableState.Cooldown)
        {
            return;
        }

        active.Cooldown -= seconds;
        if (active.Cooldown <= 0)
        {
            active.Cooldown = 0;
            SetInteractableState(entity, InteractableState.Awake);
        }
    }

    private void Activate(Entity entity, Interactable interactable)
    {
        DataAssets? data = FindData();
        if (data is null)
        {
            LogNoDataAssets(interactable.Definition);
            return;
        }

        InteractableDefinition definition;
        try
        {
            definition = data.Load<InteractableDefinition>(interactable.Definition);
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException)
        {
            LogDefinitionFailed(interactable.Definition, exception.Message);
            return;
        }

        int[] uses = definition.Offers.Select(static offer => offer.Uses).ToArray();
        ActiveInteractable active = new() { Definition = definition, State = InteractableState.Idle, Uses = uses };
        World.Add(entity, active);
        Tag idle = InteractableStates.ToTag(InteractableState.Idle);
        GrantedTags.Replace(World, entity, [], [idle]);
        bool near = IsNearAny(entity, in Interactors);
        UpdateBand(entity, near);
        ProcessDependencies(entity);
        ProcessDependents(entity);
    }

    /// <summary>Lets the active interactables that depend on the entity, which activated after them, suppress it.</summary>
    private void ProcessDependents(Entity entity)
    {
        if (!World.TryGet(entity, out EntityName name))
        {
            return;
        }

        _interactables.Clear();
        World.Query(in Interactables, (Entity other) => _interactables.Add(other));
        foreach (Entity other in _interactables)
        {
            if (other != entity && World.TryGet(other, out Interactable interactable) && interactable.Dependencies.Contains(name.Value))
            {
                ProcessDependencies(other);
            }
        }
    }

    private SavedInteractable? Save(Entity entity)
    {
        if (!World.TryGet(entity, out ActiveInteractable active))
        {
            return null;
        }

        // Only what outlasts a load is saved: a use under way, a suppression or the near band are worked out again.
        InteractableState state = active.State;
        if (state is not (InteractableState.Cooldown or InteractableState.Completed))
        {
            state = InteractableState.Awake;
        }

        return new SavedInteractable { State = state, Uses = [.. active.Uses], Cooldown = active.Cooldown };
    }

    private void Restore(Entity entity, SavedInteractable saved)
    {
        if (!World.Has<ActiveInteractable>(entity))
        {
            return;
        }

        ref ActiveInteractable active = ref World.Get<ActiveInteractable>(entity);
        if (saved.Uses.Length == active.Uses.Length)
        {
            active.Uses = [.. saved.Uses];
        }

        active.Cooldown = saved.Cooldown;

        // A saved awake interactable undoes a cooldown or completion; the near band, suppression or a use under way stay as they are.
        bool resting = active.State is InteractableState.Cooldown or InteractableState.Completed;
        bool kept = saved.State is InteractableState.Cooldown or InteractableState.Completed;
        if (active.State == saved.State || (!kept && !resting))
        {
            return;
        }

        // A save is restored over a fresh scene, so the state is set without the rules a played change follows.
        InteractableState previous = active.State;
        active.State = saved.State;
        Tag oldTag = InteractableStates.ToTag(previous);
        Tag newTag = InteractableStates.ToTag(saved.State);
        GrantedTags.Replace(World, entity, [oldTag], [newTag]);
        ProcessDependencies(entity);
    }

    private void Deactivate(Entity entity)
    {
        if (!World.TryGet(entity, out ActiveInteractable active))
        {
            return;
        }

        Tag tag = InteractableStates.ToTag(active.State);
        GrantedTags.Replace(World, entity, [tag], []);
        Entity interactor = active.Interactor;
        World.Remove<ActiveInteractable>(entity);
        if (interactor != Entity.Null && World.IsAlive(interactor))
        {
            HandleInteractableRemoved(interactor, entity);
        }
    }

    /// <summary>Takes a use from the offer: the interactable completes once every offer is used up, and otherwise rests for its cooldown.</summary>
    private void UseUp(Entity entity, int offer)
    {
        ref ActiveInteractable active = ref World.Get<ActiveInteractable>(entity);
        if (active.Uses[offer] > 0)
        {
            active.Uses[offer] -= 1;
        }

        List<InteractionOffer> offers = active.Definition.Offers;
        bool anyLeft = false;
        for (int index = 0; index < offers.Count; index++)
        {
            anyLeft |= offers[index].IsValid && active.Uses[index] != 0;
        }

        if (!anyLeft)
        {
            SetInteractableState(entity, InteractableState.Completed);
            return;
        }

        float cooldown = active.Definition.Cooldown;
        if (cooldown > 0 && SetInteractableState(entity, InteractableState.Cooldown))
        {
            World.Get<ActiveInteractable>(entity).Cooldown = cooldown;
        }
    }
}
