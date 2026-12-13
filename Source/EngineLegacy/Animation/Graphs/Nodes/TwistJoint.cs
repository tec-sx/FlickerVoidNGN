namespace FlickerVoid.EngineLegacy.Animation.Graphs.Nodes;

/// <summary>A twist joint of a <see cref="TwistNode"/>: the joint that turns, and the joint whose twist it takes a share of.</summary>
public sealed class TwistJoint
{
    /// <summary>The joint whose twist is taken, about the bone from its parent to it, or toward <see cref="Axis"/>.</summary>
    public string Source { get; set; } = "";

    /// <summary>The joint the twist is measured toward from the source at rest; empty measures it along the bone from the source's parent.</summary>
    public string Axis { get; set; } = "";

    /// <summary>The twist joint, turned from its rest about the same axis.</summary>
    public string Joint { get; set; } = "";

    /// <summary>How much of the twist the joint takes; a negative share turns it back.</summary>
    public float Share { get; set; } = 0.5f;
}
