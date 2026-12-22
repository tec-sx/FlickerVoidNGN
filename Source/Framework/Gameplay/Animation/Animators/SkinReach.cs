using System;
using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.Animators;

/// <summary>
/// How far a rig's skin reaches from its joints: each joint's place in the bind pose and the farthest vertex it weighs, which
/// bound a posed skin by a sphere about each joint. Made once per rig and shared.
/// </summary>
internal sealed class SkinReach
{
    private readonly Vector3[] _binds;
    private readonly float[] _radii;

    public SkinReach(Rig rig)
    {
        int joints = rig.JointCount;
        _binds = new Vector3[joints];
        _radii = new float[joints];
        for (int joint = 0; joint < joints; joint++)
        {
            JointTransform bind = rig.InverseBinds[joint].Inverse();
            _binds[joint] = bind.Translation;
            if (joint < rig.Radii.Length)
            {
                _radii[joint] = rig.Radii[joint];
            }
        }
    }

    /// <summary>The box, in the model's space, that the skin posed by these skin transforms stays in; empty when its reach was never measured.</summary>
    public Bounds Measure(ReadOnlySpan<JointTransform> skins)
    {
        Bounds bounds = Bounds.Empty;
        for (int joint = 0; joint < _radii.Length; joint++)
        {
            float radius = _radii[joint];
            if (radius <= 0)
            {
                continue;
            }

            JointTransform skin = skins[joint];
            Vector3 center = skin.TransformPoint(_binds[joint]);
            Vector3 scale = Vector3.Abs(skin.Scale);
            float wider = MathF.Max(scale.Y, scale.Z);
            float widest = MathF.Max(scale.X, wider);
            Vector3 reach = new Vector3(radius * widest);
            Bounds sphere = new Bounds(center - reach, center + reach);
            bounds = bounds.Include(sphere);
        }

        return bounds;
    }
}
