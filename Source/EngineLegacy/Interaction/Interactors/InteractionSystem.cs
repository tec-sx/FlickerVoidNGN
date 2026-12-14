using System.Numerics;

using Arch.Core;
using Arch.System;

using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Gameplay.Facts;
using FlickerVoid.EngineLegacy.Gameplay.Localization;
using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Interaction.Debugging;
using FlickerVoid.EngineLegacy.Interaction.Interactables;
using FlickerVoid.EngineLegacy.Physics;
using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Data;
using FlickerVoid.EngineLegacy.Runtime.Entities;
using FlickerVoid.EngineLegacy.Runtime.Events;
using FlickerVoid.EngineLegacy.Runtime.Loop;
using FlickerVoid.EngineLegacy.Runtime.Services;

using Microsoft.Extensions.Logging;

namespace FlickerVoid.EngineLegacy.Interaction.Interactors;

/// <summary>
/// Runs interactions each fixed step, as FVInteractionSystem did: interactables wake while an interactor is near, interactors focus
/// them by tracing (with a definition) or by commands, and a press of an offer's input starts it, follows its gesture and, on success,
/// does its action, applies its effects and uses it up.
/// </summary>
public sealed partial class InteractionSystem : BaseSystem<World, GameTime>
{
    private static readonly QueryDescription Interactables = new QueryDescription().WithAll<ActiveInteractable>();
    private static readonly QueryDescription Interactors = new QueryDescription().WithAll<ActiveInteractor>();
    private static readonly QueryDescription Named = new QueryDescription().WithAll<EntityName>();

    private readonly EventBus _events;
    private readonly IFactDatabase _facts;
    private readonly IServiceRegistry _services;
    private readonly ILogger<InteractionSystem> _logger;
    private readonly List<Entity> _interactors = [];
    private readonly List<Entity> _interactables = [];
    private readonly List<Vector3?> _interactorPlaces = [];
    private readonly HashSet<Entity> _nearInteractors = [];
    private bool _factsChanged;
    private double _clock;

    public InteractionSystem(Game game, InteractionSettings settings)
        : base(game.World)
    {
        _events = game.Events;
        _facts = game.Facts;
        _services = game.Services;
        _logger = game.LoggerFactory.CreateLogger<InteractionSystem>();
        Settings = settings;
        ArrayRegistry.Add<ActiveInteractable>();
        ArrayRegistry.Add<ActiveInteractor>();
        ArrayRegistry.Add<UsePoint>();
        ArrayRegistry.Add<UseSweep>();
        ArrayRegistry.Add<InteractorFocus>();
        ArrayRegistry.Add<InteractionCommit>();
        game.Lifecycle.OnActivate((Entity entity, ref Interactable interactable) => Activate(entity, interactable));
        game.Lifecycle.OnDeactivate((Entity entity, ref Interactable _) => Deactivate(entity));
        game.Lifecycle.OnActivate((Entity entity, ref Interactor interactor) => ActivateInteractor(entity, interactor));
        game.Lifecycle.OnDeactivate((Entity entity, ref Interactor _) => Stop(entity));
        _events.Handle((in FocusCommand command) => Focus(command.Interactor, command.Target));
        _events.Handle((in InteractionInput input) => Push(input));
        _facts.FactChanged += HandleFactChanged;
        game.SaveStates.Add<SavedInteractable>("interactable", Save, Restore);
    }

    public InteractionSettings Settings { get; }

    /// <summary>Seconds the interaction has run, by its fixed steps; the debug interface's inputs are timed by it.</summary>
    public double Clock => _clock;

    /// <summary>What the watched interactor did last, kept for the debug interface.</summary>
    public InteractionDebug Debug { get; } = new();

    /// <summary>The offers of the interactor's focus it can see, heaviest first: hidden ones whose conditions fail are left out.</summary>
    public IReadOnlyList<OfferView> GetOffers(Entity interactor)
    {
        if (!TryGetFocus(interactor, out Entity target))
        {
            return [];
        }

        return GetOffers(interactor, target);
    }

    /// <summary>The offers of any interactable as the interactor sees them, such as the one under the mouse, heaviest first.</summary>
    public IReadOnlyList<OfferView> GetOffers(Entity interactor, Entity target)
    {
        List<OfferView> offers = [];
        if (!World.IsAlive(interactor) || !IsInteractable(target))
        {
            return offers;
        }

        ActiveInteractable active = World.Get<ActiveInteractable>(target);
        ConditionContext context = CreateContext(interactor, target);
        List<InteractionOffer> definitionOffers = active.Definition.Offers;
        for (int index = 0; index < definitionOffers.Count; index++)
        {
            InteractionOffer offer = definitionOffers[index];
            if (!offer.IsValid)
            {
                continue;
            }

            bool available = IsOfferAvailable(interactor, offer, context);
            ConditionFailurePresentation presentation = offer.Conditions.FailurePresentation;
            if (!available && presentation == ConditionFailurePresentation.Hidden)
            {
                continue;
            }

            LocalizedText reason = new();
            if (!available && presentation == ConditionFailurePresentation.ShowLockedWithReason)
            {
                reason = offer.Conditions.FailureReason;
                if (reason.IsEmpty)
                {
                    string described = offer.Conditions.Describe();
                    reason = new LocalizedText("", described);
                }
            }

            offers.Add(new OfferView(offer.Input, offer.Action, offer.Gesture, offer.Display, offer.Weight, active.Uses[index], available, reason));
        }

        offers.Sort(static (a, b) =>
        {
            if (a.Weight != b.Weight)
            {
                return b.Weight.CompareTo(a.Weight);
            }

            return string.CompareOrdinal(a.Input.Name, b.Input.Name);
        });
        return offers;
    }

    /// <summary>The interactable the interactor is focused on, or <see cref="Entity.Null"/>.</summary>
    public Entity GetFocus(Entity interactor)
    {
        TryGetFocus(interactor, out Entity target);
        return target;
    }

    public override void Update(in GameTime t)
    {
        float seconds = (float)t.Elapsed.TotalSeconds;
        _clock += seconds;
        _interactors.Clear();
        World.Query(in Interactors, (Entity entity) => _interactors.Add(entity));
        UpdateInteractables(seconds);
        foreach (Entity interactor in _interactors)
        {
            UpdateInteractor(interactor, seconds);
        }

        if (_factsChanged)
        {
            _factsChanged = false;
            foreach (Entity interactor in _interactors)
            {
                RefreshFocusedOffers(interactor);
            }
        }
    }

    public override void Dispose()
    {
        _facts.FactChanged -= HandleFactChanged;
        base.Dispose();
    }

    private void HandleFactChanged(Tag tag, int previous, int value) => _factsChanged = true;

    private void RefreshFocusedOffers(Entity interactor)
    {
        if (World.IsAlive(interactor) && World.Has<InteractorFocus>(interactor))
        {
            RefreshOffers(interactor, force: true);
        }
    }

    private void UpdateInteractor(Entity interactor, float seconds)
    {
        if (!World.IsAlive(interactor) || !World.TryGet(interactor, out ActiveInteractor? active) || active is null)
        {
            return;
        }

        BlendMode(active, seconds);

        // The focused entity went away without stopping (destroyed, or its interactable removed).
        if (World.TryGet(interactor, out InteractorFocus focus) && !IsInteractable(focus.Target))
        {
            HandleInteractableRemoved(interactor, focus.Target);
        }

        if (World.Has<InteractionCommit>(interactor))
        {
            Advance(interactor, seconds);
            return;
        }

        bool near = _nearInteractors.Contains(interactor);
        RefreshState(interactor, active, near);
        if (active.State != InteractorState.Awake)
        {
            // An interactor focused by commands keeps its focus while nothing is near, as a click on a far door walks it there.
            bool releases = active.State == InteractorState.Suppressed || active.Tracing;
            if (releases && World.Has<InteractorFocus>(interactor))
            {
                Release(interactor);
                RefreshOffers(interactor, force: true);
            }

            return;
        }

        if (!active.Tracing)
        {
            return;
        }

        active.SinceTrace += seconds;
        if (active.SinceTrace >= active.Detection.TickInterval)
        {
            active.SinceTrace = 0;
            Trace(interactor, active);
        }
    }

    /// <summary>Idle while no interactable is near and awake while one is; suppressed and interacting are left alone.</summary>
    private void RefreshState(Entity interactor, ActiveInteractor active, bool near)
    {
        if (active.State is not (InteractorState.Idle or InteractorState.Awake))
        {
            return;
        }

        InteractorState state = InteractorState.Idle;
        if (near)
        {
            state = InteractorState.Awake;
        }

        SetState(interactor, active, state);
    }

    private void SetState(Entity interactor, ActiveInteractor active, InteractorState state)
    {
        if (active.State == state)
        {
            return;
        }

        active.State = state;
        _events.Send(new InteractorStateChangedEvent(interactor, state));
    }

    /// <summary>Whether an entity the query finds is near the entity, as an interactable is near an interactor (worked out live, off the step).</summary>
    private bool IsNearAny(Entity entity, in QueryDescription others)
    {
        Vector3? place = FindPlace(entity);
        bool near = false;
        World.Query(in others, (Entity other) =>
        {
            if (!near)
            {
                Vector3? otherPlace = FindPlace(other);
                near = AreNear(place, otherPlace);
            }
        });
        return near;
    }

    /// <summary>Whether two places are within <see cref="InteractionSettings.NearDistance"/>; an entity without a place is near everything.</summary>
    private bool AreNear(Vector3? first, Vector3? second)
    {
        if (first is not { } from || second is not { } to)
        {
            return true;
        }

        float near = Settings.NearDistance.Value;
        return Vector3.DistanceSquared(from, to) <= near * near;
    }

    private Vector3? FindPlace(Entity entity)
    {
        if (World.TryGet(entity, out Transform transform))
        {
            return transform.Position;
        }

        return null;
    }

    private void Focus(Entity interactor, Entity target)
    {
        if (!TryGetActive(interactor, out _))
        {
            return;
        }

        if (!IsInteractable(target))
        {
            target = Entity.Null;
        }

        TryGetFocus(interactor, out Entity current);
        if (current == target)
        {
            return;
        }

        SetFocus(interactor, target);
        RefreshOffers(interactor, force: true);
    }

    /// <summary>Moves the focus: the old interactable loses the interactor and the new one finds it.</summary>
    private void SetFocus(Entity interactor, Entity target)
    {
        TryGetFocus(interactor, out Entity previous);
        if (previous != Entity.Null)
        {
            ref ActiveInteractable lost = ref World.Get<ActiveInteractable>(previous);
            if (lost.Interactor == interactor)
            {
                lost.Interactor = Entity.Null;
            }
        }

        if (target == Entity.Null)
        {
            if (World.Has<InteractorFocus>(interactor))
            {
                World.Remove<InteractorFocus>(interactor);
            }
        }
        else
        {
            ref ActiveInteractable found = ref World.Get<ActiveInteractable>(target);
            found.Interactor = interactor;
            if (World.Has<InteractorFocus>(interactor))
            {
                World.Set(interactor, new InteractorFocus(target));
            }
            else
            {
                World.Add(interactor, new InteractorFocus(target));
            }
        }

        _events.Send(new FocusChangedEvent(interactor, target) { Previous = previous });
    }

    private void Release(Entity interactor)
    {
        if (World.Has<InteractorFocus>(interactor))
        {
            SetFocus(interactor, Entity.Null);
        }
    }

    /// <summary>
    /// Works out the offers the interactor is shown again and sends <see cref="OffersChangedEvent"/> when they changed, or always when
    /// forced; when they changed, the first hover or automatic offer that can be done starts at once.
    /// </summary>
    private void RefreshOffers(Entity interactor, bool force)
    {
        if (!World.IsAlive(interactor) || !World.TryGet(interactor, out ActiveInteractor? active) || active is null)
        {
            return;
        }

        IReadOnlyList<OfferView> offers = GetOffers(interactor);
        bool changed = !offers.SequenceEqual(active.Offers);
        active.Offers = offers;
        if (changed || force)
        {
            _events.Send(new OffersChangedEvent(interactor));
        }

        if (changed)
        {
            BeginHover(interactor, active);
        }
    }

    private bool IsOfferAvailable(Entity interactor, InteractionOffer offer, ConditionContext context)
    {
        if (World.TryGet(interactor, out ActiveInteractor? active) && active is not null && active.BlockedActions.Contains(offer.Action))
        {
            return false;
        }

        return offer.Conditions.Evaluate(context);
    }

    private bool IsInteractable(Entity entity) => entity != Entity.Null && World.IsAlive(entity) && World.Has<ActiveInteractable>(entity);

    private bool TryGetFocus(Entity interactor, out Entity target)
    {
        target = Entity.Null;
        if (!World.IsAlive(interactor) || !World.TryGet(interactor, out InteractorFocus focus) || !IsInteractable(focus.Target))
        {
            return false;
        }

        target = focus.Target;
        return true;
    }

    private Entity FindNamed(string name)
    {
        Entity found = Entity.Null;
        World.Query(in Named, (Entity entity, ref EntityName named) =>
        {
            if (found == Entity.Null && named.Value == name)
            {
                found = entity;
            }
        });
        return found;
    }

    private ConditionContext CreateContext(Entity interactor, Entity target)
    {
        WorldEntityView instigator = new(World, interactor);
        WorldEntityView acted = new(World, target);
        return new ConditionContext(_facts) { Instigator = instigator, Target = acted, Services = _services };
    }

    private IPhysicsSystem? FindPhysics() => _services.GetService<IPhysicsSystem>();

    private DataAssets? FindData() => _services.GetService<DataAssets>();

    [LoggerMessage(Level = LogLevel.Warning, Message = "The interactable {Definition} has no data assets to load its definition from; it stays inactive.")]
    private partial void LogNoDataAssets(string definition);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The definition {Definition} can't be read, so it isn't used: {Reason}")]
    private partial void LogDefinitionFailed(string definition, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The interactor mode {Mode} is not declared in the interactor's definition.")]
    private partial void LogUnknownMode(string mode);
}
