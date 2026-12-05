using Arch.Core;

using FlickerVoid.Engine.Gameplay.Tags;
using FlickerVoid.Engine.Runtime.Data;
using FlickerVoid.Engine.Runtime.Entities;

namespace FlickerVoid.Engine.Interaction.Interactors;

/// <summary>The interactors' side: their definitions, state and suppression, granted tags, the mode stack and its blend, and tracing on and off.</summary>
public sealed partial class InteractionSystem
{
    /// <summary>The interactor's state, or <see cref="InteractorState.Idle"/> for an entity that is not one.</summary>
    public InteractorState GetInteractorState(Entity interactor)
    {
        if (!TryGetActive(interactor, out ActiveInteractor? active))
        {
            return InteractorState.Idle;
        }

        return active.State;
    }

    /// <summary>The detection the interactor traces with now, blended toward its top mode's; null for one that never traces.</summary>
    public InteractorDetection? GetDetection(Entity interactor)
    {
        if (!TryGetActive(interactor, out ActiveInteractor? active) || active.ActiveMode is null)
        {
            return null;
        }

        return active.Detection;
    }

    /// <summary>The tag of the mode on top of the interactor's stack; none for one without modes.</summary>
    public Tag GetActiveMode(Entity interactor)
    {
        if (!TryGetActive(interactor, out ActiveInteractor? active) || active.ActiveMode is null)
        {
            return default;
        }

        return active.ActiveMode.Tag;
    }

    public bool HasMode(Entity interactor, Tag mode)
    {
        return TryGetActive(interactor, out ActiveInteractor? active) && active.Modes.Exists(entry => entry.Mode.Tag == mode);
    }

    /// <summary>
    /// Pushes a mode its definition declares onto the interactor's stack with a priority (pushing it again moves it); the highest
    /// priority traces, the latest pushed of equals. False when the definition doesn't declare it.
    /// </summary>
    public bool PushMode(Entity interactor, Tag mode, int priority = 0)
    {
        if (!TryGetActive(interactor, out ActiveInteractor? active) || active.Definition?.FindMode(mode) is not { } found)
        {
            LogUnknownMode(mode.Name);
            return false;
        }

        if (found == active.Definition.DefaultMode)
        {
            return true;
        }

        active.Modes.RemoveAll(entry => entry.Mode == found);
        uint order = active.NextPushOrder;
        active.NextPushOrder = order + 1;
        active.Modes.Add(new InteractorModeEntry(found, priority, order));
        ApplyTopMode(interactor, active);
        return true;
    }

    /// <summary>Takes a pushed mode off the interactor's stack; the default mode stays.</summary>
    public bool RemoveMode(Entity interactor, Tag mode)
    {
        if (!TryGetActive(interactor, out ActiveInteractor? active))
        {
            return false;
        }

        int removed = active.Modes.RemoveAll(entry => entry.Priority != int.MinValue && entry.Mode.Tag == mode);
        if (removed > 0)
        {
            ApplyTopMode(interactor, active);
        }

        return removed > 0;
    }

    /// <summary>Takes every pushed mode off the interactor's stack, leaving the default.</summary>
    public void ClearModes(Entity interactor)
    {
        if (!TryGetActive(interactor, out ActiveInteractor? active))
        {
            return;
        }

        active.Modes.RemoveAll(entry => entry.Priority != int.MinValue);
        ApplyTopMode(interactor, active);
    }

    /// <summary>Starts the interactor tracing again, if its definition has a mode to trace with.</summary>
    public void EnableTracing(Entity interactor)
    {
        if (TryGetActive(interactor, out ActiveInteractor? active) && active.ActiveMode is not null)
        {
            active.Tracing = true;
            active.SinceTrace = float.MaxValue;
        }
    }

    /// <summary>Stops the interactor tracing: its interaction is cancelled and its focus released.</summary>
    public void DisableTracing(Entity interactor)
    {
        if (!TryGetActive(interactor, out ActiveInteractor? active))
        {
            return;
        }

        CancelInteraction(interactor, InteractionEnds.Player);
        active.Tracing = false;
        Release(interactor);
        RefreshOffers(interactor, force: true);
    }

    public bool IsTracing(Entity interactor) => TryGetActive(interactor, out ActiveInteractor? active) && active.Tracing;

    /// <summary>Gives the interactor a tag, which it owns and offers' conditions (<c>interactorTags</c>) read.</summary>
    public void GrantTag(Entity interactor, Tag tag)
    {
        if (!tag.IsValid || !TryGetActive(interactor, out ActiveInteractor? active) || active.GrantedTags.Contains(tag))
        {
            return;
        }

        active.GrantedTags.Add(tag);
        GrantedTags.Replace(World, interactor, [], [tag]);
        RefreshOffers(interactor, force: true);
    }

    /// <summary>Takes a tag back that the interactor was granted.</summary>
    public void RemoveTag(Entity interactor, Tag tag)
    {
        if (!TryGetActive(interactor, out ActiveInteractor? active) || !active.GrantedTags.Remove(tag))
        {
            return;
        }

        GrantedTags.Replace(World, interactor, [tag], []);
        RefreshOffers(interactor, force: true);
    }

    /// <summary>Works the interactor's offers out again and sends them, as when something its offers' conditions read changed.</summary>
    public void RequestOfferRefresh(Entity interactor) => RefreshOffers(interactor, force: true);

    private void SuppressInteractor(Entity interactor, ActiveInteractor active, Tag reason)
    {
        if (active.Suppressions.Contains(reason))
        {
            return;
        }

        active.Suppressions.Add(reason);
        CancelInteraction(interactor, InteractionEnds.Suppressed, InteractionEnd.Suppressed);
        SetState(interactor, active, InteractorState.Suppressed);
    }

    private void UnsuppressInteractor(Entity interactor, ActiveInteractor active, Tag reason)
    {
        if (!active.Suppressions.Remove(reason) || active.Suppressions.Count > 0 || active.State != InteractorState.Suppressed)
        {
            return;
        }

        InteractorState state = InteractorState.Idle;
        if (HasInteractablesNear(interactor))
        {
            state = InteractorState.Awake;
        }

        SetState(interactor, active, state);
    }

    private void ActivateInteractor(Entity entity, Interactor interactor)
    {
        ActiveInteractor active = new() { Kind = interactor.Kind };
        active.Ignored.Add(entity);
        foreach (string name in interactor.Ignored)
        {
            Entity ignored = FindNamed(name);
            if (ignored != Entity.Null)
            {
                active.Ignored.Add(ignored);
            }
        }

        if (LoadInteractor(interactor.Definition) is { } definition)
        {
            active.Definition = definition;
            if (definition.Kind.IsValid)
            {
                active.Kind = definition.Kind;
            }

            active.BlockedActions.AddRange(definition.BlockedActions);
            active.GrantedTags.AddRange(definition.GrantedTags);
            if (definition.DefaultMode is { } mode)
            {
                active.Modes.Add(new InteractorModeEntry(mode, int.MinValue, 0));
                active.NextPushOrder = 1;
                active.ActiveMode = mode;
                active.Detection = mode.Detection;
                active.BlendTarget = mode.Detection;
                active.Tracing = true;
            }
        }

        World.Add(entity, active);
        GrantedTags.Replace(World, entity, [], active.GrantedTags);
        RefreshState(entity, active);
    }

    private InteractorDefinition? LoadInteractor(string path)
    {
        if (path.Length == 0)
        {
            return null;
        }

        DataAssets? data = FindData();
        if (data is null)
        {
            LogNoDataAssets(path);
            return null;
        }

        try
        {
            return data.Load<InteractorDefinition>(path);
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException)
        {
            LogDefinitionFailed(path, exception.Message);
            return null;
        }
    }

    private void Stop(Entity interactor)
    {
        if (World.TryGet(interactor, out InteractionCommit commit))
        {
            Finish(interactor, commit, InteractionEnd.Cancelled, InteractionEnds.Player);
        }

        Release(interactor);
        if (World.TryGet(interactor, out ActiveInteractor? active) && active is not null)
        {
            GrantedTags.Replace(World, interactor, active.GrantedTags, []);
            World.Remove<ActiveInteractor>(interactor);
        }

        Debug.Forget(interactor);
    }

    /// <summary>Makes the top of the mode stack the active mode, blending into its detection over its blend time.</summary>
    private void ApplyTopMode(Entity interactor, ActiveInteractor active)
    {
        InteractorModeEntry? top = null;
        foreach (InteractorModeEntry entry in active.Modes)
        {
            bool higher = top is not { } best || entry.Priority > best.Priority || (entry.Priority == best.Priority && entry.PushOrder > best.PushOrder);
            if (higher)
            {
                top = entry;
            }
        }

        if (top is not { } winner || winner.Mode == active.ActiveMode)
        {
            return;
        }

        Tag previous = default;
        if (active.ActiveMode is not null)
        {
            previous = active.ActiveMode.Tag;
        }

        InteractorMode mode = winner.Mode;
        active.ActiveMode = mode;
        active.BlendFrom = active.Detection;
        active.BlendTarget = mode.Detection;
        active.BlendElapsed = 0;
        active.BlendDuration = mode.BlendTime;
        if (active.BlendDuration <= 0)
        {
            active.Detection = mode.Detection;
        }
        else
        {
            // What can't blend switches at once; the offset, radius, range and scoring follow in BlendMode.
            active.Detection = active.Detection with
            {
                Channel = mode.Detection.Channel,
                TickInterval = mode.Detection.TickInterval,
                TraceOrigin = mode.Detection.TraceOrigin,
                Overlay = mode.Detection.Overlay,
            };
        }

        _events.Send(new InteractorModeChangedEvent(interactor, mode.Tag, previous));
    }

    private static void BlendMode(ActiveInteractor active, float seconds)
    {
        if (active.BlendDuration <= 0)
        {
            return;
        }

        active.BlendElapsed += seconds;
        float alpha = Math.Clamp(active.BlendElapsed / active.BlendDuration, 0, 1);
        active.Detection = InteractorDetection.Lerp(active.BlendFrom, active.BlendTarget, alpha);
        if (alpha >= 1)
        {
            active.BlendDuration = 0;
        }
    }

    private bool TryGetActive(Entity interactor, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out ActiveInteractor? active)
    {
        active = null;
        return World.IsAlive(interactor) && World.TryGet(interactor, out active) && active is not null;
    }

    /// <summary>Activates an interactor made in code while playing, which the lifecycle never saw; outside queries only.</summary>
    private void EnsureActive(Entity interactor)
    {
        if (World.IsAlive(interactor) && World.TryGet(interactor, out Interactor found) && !World.Has<ActiveInteractor>(interactor))
        {
            ActivateInteractor(interactor, found);
        }
    }

    private void ActivateUnseenInteractors()
    {
        _unseen.Clear();
        World.Query(in Unseen, (Entity entity) => _unseen.Add(entity));
        foreach (Entity interactor in _unseen)
        {
            EnsureActive(interactor);
        }
    }
}
