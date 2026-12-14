using Arch.Core;

using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Interaction.Interactors;
using FlickerVoid.EngineLegacy.Physics;

namespace FlickerVoid.EngineLegacy.Interaction.Debugging;

/// <summary>
/// What the interaction did last for the watched interactor (the first that traces or presses), kept for the debug interface: the trace and what
/// it hit, the occlusion test's hit, the last input, how it went, and the interaction under way.
/// </summary>
public sealed class InteractionDebug
{
    private readonly List<RayHit> _hits = [];

    public Entity Interactor { get; private set; } = Entity.Null;

    public DebugTrace? Trace { get; private set; }

    public IReadOnlyList<RayHit> Hits => _hits;

    /// <summary>What the last occlusion test met; null when it met nothing.</summary>
    public RayHit? Occlusion { get; private set; }

    /// <summary>The interactable the last occlusion test looked for.</summary>
    public Entity OcclusionTarget { get; private set; } = Entity.Null;

    public Tag LastInput { get; private set; }

    /// <summary>When the last input came, in seconds of the game's clock.</summary>
    public double LastInputTime { get; private set; }

    public DebugOutcome Outcome { get; private set; }

    public Tag ActiveAction { get; private set; }

    public float Progress { get; private set; }

    /// <summary>Watches the interactor if none is watched yet, or it is the watched one; false for any other.</summary>
    public bool Watch(Entity interactor)
    {
        if (Interactor == Entity.Null)
        {
            Interactor = interactor;
        }

        return Interactor == interactor;
    }

    /// <summary>Stops watching the interactor, so the next that traces is watched.</summary>
    public void Forget(Entity interactor)
    {
        if (Interactor != interactor)
        {
            return;
        }

        Interactor = Entity.Null;
        Trace = null;
        _hits.Clear();
        Occlusion = null;
    }

    public void RecordTrace(Entity interactor, DebugTrace trace, IReadOnlyList<RayHit> hits)
    {
        if (!Watch(interactor))
        {
            return;
        }

        Trace = trace;
        _hits.Clear();
        _hits.AddRange(hits);
    }

    public void RecordOcclusion(Entity interactor, Entity target, RayHit? hit)
    {
        if (!Watch(interactor))
        {
            return;
        }

        OcclusionTarget = target;
        Occlusion = hit;
    }

    public void RecordInput(Entity interactor, Tag input, double time)
    {
        if (!Watch(interactor))
        {
            return;
        }

        LastInput = input;
        LastInputTime = time;
        Outcome = DebugOutcome.NoPrompt;
    }

    public void RecordOutcome(Entity interactor, DebugOutcome outcome)
    {
        if (Watch(interactor))
        {
            Outcome = outcome;
        }
    }

    public void RecordProgress(Entity interactor, Tag action, float progress)
    {
        if (!Watch(interactor))
        {
            return;
        }

        ActiveAction = action;
        Progress = progress;
    }

    /// <summary>The interactor's interaction ended.</summary>
    public void RecordEnd(Entity interactor)
    {
        if (Watch(interactor))
        {
            ActiveAction = default;
            Progress = 0;
        }
    }
}
