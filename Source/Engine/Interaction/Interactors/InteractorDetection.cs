using System.Numerics;

using FlickerVoid.Engine.Gameplay.Tags;

namespace FlickerVoid.Engine.Interaction.Interactors;

/// <summary>How an interactor traces for interactables in one of its modes, and how it picks between the ones it finds.</summary>
public sealed record InteractorDetection
{
    public TraceOrigin TraceOrigin { get; init; } = TraceOrigin.Character;

    /// <summary>Metres from the trace's start in its view's space: x to the right, y up and z forward.</summary>
    public Vector3 TraceOffset { get; init; }

    /// <summary>The radius in metres of the sphere swept along the trace; 0 traces a line.</summary>
    public float TraceRadius { get; init; } = 0.15f;

    /// <summary>How far in metres the trace reaches.</summary>
    public float TraceRange { get; init; } = 2.5f;

    /// <summary>Seconds between traces.</summary>
    public float TickInterval { get; init; } = 0.1f;

    /// <summary>The detection channel: only interactables of the same <see cref="Interactables.InteractableDefinition.Channel"/> are found; none is the default channel.</summary>
    public Tag Channel { get; init; }

    /// <summary>How much being near the camera's line of sight counts when picking between candidates.</summary>
    public float AlignmentWeight { get; init; } = 1;

    /// <summary>Degrees off the camera's line of sight at which alignment stops counting, from 1 to 90.</summary>
    public float AlignmentAngle { get; init; } = 30;

    /// <summary>How much being near counts when picking between candidates.</summary>
    public float DistanceWeight { get; init; } = 0.5f;

    /// <summary>A view the interface lays over the screen while the mode is on, such as a magnifier's; empty shows none.</summary>
    public string Overlay { get; init; } = string.Empty;

    /// <summary>
    /// The settings a part of the way from <paramref name="from"/> to <paramref name="to"/>: the offset, radius, range and scoring
    /// blend, and the rest are <paramref name="to"/>'s at once.
    /// </summary>
    public static InteractorDetection Lerp(InteractorDetection from, InteractorDetection to, float alpha)
    {
        return to with
        {
            TraceOffset = Vector3.Lerp(from.TraceOffset, to.TraceOffset, alpha),
            TraceRadius = float.Lerp(from.TraceRadius, to.TraceRadius, alpha),
            TraceRange = float.Lerp(from.TraceRange, to.TraceRange, alpha),
            AlignmentWeight = float.Lerp(from.AlignmentWeight, to.AlignmentWeight, alpha),
            AlignmentAngle = float.Lerp(from.AlignmentAngle, to.AlignmentAngle, alpha),
            DistanceWeight = float.Lerp(from.DistanceWeight, to.DistanceWeight, alpha),
        };
    }
}
