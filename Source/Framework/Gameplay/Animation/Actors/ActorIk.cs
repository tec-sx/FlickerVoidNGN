using System.Collections.Generic;
using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.Actors;

/// <summary>The actor's IK: its limbs, the animation-driven targets and the look.</summary>
public sealed class ActorIk : IAnimationData
{
    /// <summary>The IK handles by name, such as <c>Arm.Left</c>; everything else names a limb.</summary>
    public Dictionary<string, ActorLimb> Limbs = new Dictionary<string, ActorLimb>();

    /// <summary>The animation-driven targets, by the limb they drive.</summary>
    public Dictionary<string, ActorDrivenTarget> AnimationDriven = new Dictionary<string, ActorDrivenTarget>();

    public ActorLook Look = new ActorLook();

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        Limbs = reader.ReadObjectMap(data, "limbs", Limbs);
        AnimationDriven = reader.ReadObjectMap(data, "animationDriven", AnimationDriven);
        Look = reader.ReadObject(data, "look", Look);
    }
}
