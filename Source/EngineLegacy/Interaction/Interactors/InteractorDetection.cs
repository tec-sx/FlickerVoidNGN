using System.Numerics;

using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Interaction.Interactors;

/// <summary>How an interactor traces for interactables in one of its modes, and how it picks between the ones it finds.</summary>
public sealed record InteractorDetection
{
    /// <summary>The narrowest <see cref="AlignmentAngle"/> scoring uses, as Unreal clamped it.</summary>
    public const float MinAlignmentAngle = 1;

    /// <summary>The widest <see cref="AlignmentAngle"/> scoring uses.</summary>
    public const float MaxAlignmentAngle = 90;

    public TraceOrigin TraceOrigin { get; set; } = TraceOrigin.Character;

    /// <summary>Metres from the trace's start in its view's space: x to the right, y up and z forward.</summary>
    public Vector3 TraceOffset { get; set; }

    /// <summary>The radius in metres of the sphere swept along the trace; 0 traces a line.</summary>
    public float TraceRadius { get; set; } = 0.15f;

    /// <summary>How far in metres the trace reaches.</summary>
    public float TraceRange { get; set; } = 2.5f;

    /// <summary>Seconds between traces.</summary>
    public float TickInterval { get; set; } = 0.1f;

    /// <summary>The detection channel: only interactables of the same <see cref="Interactables.InteractableDefinition.Channel"/> are found; none is the default channel.</summary>
    public Tag Channel { get; set; }

    /// <summary>How much being near the camera's line of sight counts when picking between candidates.</summary>
    public float AlignmentWeight { get; set; } = 1;

    /// <summary>Degrees off the camera's line of sight at which alignment stops counting, from 1 to 90; scoring clamps it to them.</summary>
    public float AlignmentAngle { get; set; } = 30;

    /// <summary>How much being near counts when picking between candidates.</summary>
    public float DistanceWeight { get; set; } = 0.5f;

    /// <summary>A view the interface lays over the screen while the mode is on, such as a magnifier's; empty shows none.</summary>
    public string Overlay { get; set; } = string.Empty;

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
