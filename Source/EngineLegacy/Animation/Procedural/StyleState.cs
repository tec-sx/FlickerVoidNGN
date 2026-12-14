using System.Numerics;

using FlickerVoid.EngineLegacy.Animation.Characters;

namespace FlickerVoid.EngineLegacy.Animation.Procedural;

/// <summary>What a character's locomotion style node keeps from frame to frame: the style it blended to, its time and its springs.</summary>
internal sealed class StyleState
{
    public LocomotionStyle Style { get; } = new();

    public bool Started { get; set; }

    public float Time { get; set; }

    /// <summary>The wrists' offsets from where the clips hold them and their speeds, left then right.</summary>
    public Vector3[] Wrists { get; } = new Vector3[2];

    public Vector3[] WristSpeeds { get; } = new Vector3[2];

    /// <summary>The feet's offsets side to side and their speeds, left then right.</summary>
    public float[] Feet { get; } = new float[2];

    public float[] FootSpeeds { get; } = new float[2];
}
