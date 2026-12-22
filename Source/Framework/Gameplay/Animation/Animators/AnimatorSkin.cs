using System;
using System.Numerics;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Framework.Gameplay.Animation.Animators;

/// <summary>
/// An animator's last pose as its skin is drawn, read in one look-up: its joints, scales and morph weights in the actor's own
/// arrays, which stay as they are until its next pose; how often it changed; and the box the skin stays in.
/// </summary>
public struct AnimatorSkin
{
    /// <summary>Two float4s a rig joint, a dual quaternion (the rotation, then the dual part), from the start.</summary>
    public Vector4[]? Joints;

    public int JointCount;

    /// <summary>A float4 a joint, from the start; null while nothing scales its joints.</summary>
    public Vector4[]? Scales;

    public float[] Morphs;

    /// <summary>Moves on each frame the pose changed; 0 before the first.</summary>
    public int Version;

    /// <summary>The box, in the model's space, that the skin stays in; empty when its rig's reach was never measured.</summary>
    public Bounds Bounds;
}
