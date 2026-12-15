using System.Collections.Generic;
using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.Actors;

/// <summary>A kick that travels through joints in turn, such as a hit or a flinch.</summary>
public sealed class ActorImpulse : IAnimationData
{
    public List<ActorImpulseJoint> Joints = new List<ActorImpulseJoint>();

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        Joints = reader.ReadObjects(data, "joints", Joints);
    }
}
