using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.Graphs.Nodes;

/// <summary>A twist joint of a <see cref="TwistNode"/>: the joint that turns, and the joint whose twist it takes a share of.</summary>
public sealed class TwistJoint : IAnimationData
{
    /// <summary>The joint whose twist is taken, about the bone from its parent to it, or toward <see cref="Axis"/>.</summary>
    public string Source = "";

    /// <summary>The joint the twist is measured toward from the source at rest; empty measures it along the bone from the source's parent.</summary>
    public string Axis = "";

    /// <summary>The twist joint, turned from its rest about the same axis.</summary>
    public string Joint = "";

    /// <summary>How much of the twist the joint takes; a negative share turns it back.</summary>
    public float Share = 0.5f;

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        Source = reader.ReadString(data, "source", Source);
        Axis = reader.ReadString(data, "axis", Axis);
        Joint = reader.ReadString(data, "joint", Joint);
        Share = reader.ReadFloat(data, "share", Share);
    }
}
