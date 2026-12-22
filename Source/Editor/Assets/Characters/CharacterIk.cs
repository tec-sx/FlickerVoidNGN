using System.Collections.Generic;
using Straylight.Extensions.Gameplay.Character.Feet;

using Straylight.Framework.Gameplay.Animation.Actors;

namespace Straylight.Editor.Assets.Characters;

/// <summary>A character's IK as the Character Tool shows it: the actor file's limbs, targets and look, and the Character extension's feet beside them.</summary>
public sealed class CharacterIk
{
    public Dictionary<string, ActorLimb> Limbs = new Dictionary<string, ActorLimb>();

    public Dictionary<string, ActorDrivenTarget> AnimationDriven = new Dictionary<string, ActorDrivenTarget>();

    public ActorLook Look = new ActorLook();

    public CharacterFeet Feet = new CharacterFeet();
}
