using System.Numerics;
using Straylight.Framework.Gameplay.Animation.Actors;
using Straylight.Framework.Gameplay.Animation.Procedural;

namespace Straylight.Extensions.Gameplay.Character.Styles;

/// <summary>What a character's locomotion style node keeps from frame to frame: the style it blended to, its time and its springs.</summary>
internal sealed class StyleState
{
    public readonly LocomotionStyle Style = new LocomotionStyle();

    public bool Started;

    public float Time;

    /// <summary>The wrists' offsets from where the clips hold them and their speeds, left then right.</summary>
    public readonly Vector3[] Wrists = new Vector3[2];

    public readonly Vector3[] WristSpeeds = new Vector3[2];

    /// <summary>The feet's offsets side to side and their speeds, left then right.</summary>
    public readonly float[] Feet = new float[2];

    public readonly float[] FootSpeeds = new float[2];
}
