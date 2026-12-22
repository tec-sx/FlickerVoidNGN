using System;
using System.Numerics;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Framework.Gameplay.Animation.Skeletons;

/// <summary>
/// A model's rig matched to the skeleton its actor is posed on, by joint names, which turns a pose in model space into the
/// skin transforms the renderer blends: each rig joint's place in the model times the inverse of its bind pose, as a dual
/// quaternion, with a scale beside it when the rig or the pose scales joints. A rig joint the skeleton lacks, such as an extra
/// weapon bone, moves with its nearest ancestor that it has; one with no such ancestor stays in the bind pose. Made once per
/// rig and skeleton, and shared.
/// </summary>
public sealed class RigBinding
{
    private const float ScaleTolerance = 1e-5f;

    private readonly int[] _joints;
    private readonly int[] _followed;

    public RigBinding(Rig rig, Skeleton skeleton)
    {
        Rig = rig;
        Skeleton = skeleton;
        _joints = new int[rig.JointCount];
        _followed = new int[rig.JointCount];
        for (int joint = 0; joint < rig.JointCount; joint++)
        {
            int target = skeleton.Find(rig.Names[joint]);
            _joints[joint] = target;
            _followed[joint] = FindFollowed(joint, target);
        }

        IsScaled = HasScale(rig.InverseBinds) || HasScale(skeleton.RestPose);
    }

    public readonly Rig Rig;

    public readonly Skeleton Skeleton;

    /// <summary>The skeleton's joint each rig joint takes its place from, -1 for none.</summary>
    public ReadOnlySpan<int> Joints => _joints;

    /// <summary>Whether the rig's bind pose or the skeleton's rest pose scales a joint, so skins need their scales.</summary>
    public readonly bool IsScaled;

    /// <summary>Whether any of the transforms scales by other than one.</summary>
    public static bool HasScale(ReadOnlySpan<JointTransform> transforms)
    {
        foreach (JointTransform transform in transforms)
        {
            Vector3 away = Vector3.Abs(transform.Scale - Vector3.One);
            if (away.X > ScaleTolerance || away.Y > ScaleTolerance || away.Z > ScaleTolerance)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The skeleton's rest pose in the rig's proportions, in parent space: each joint the rig has rests where the rig's own rest
    /// puts it in the model, and each it lacks where the skeleton's rest puts it from its parent, so a body at rest keeps the
    /// mesh as it was bound and clips keep the mesh's own bone lengths.
    /// </summary>
    public JointTransform[] FitRest()
    {
        JointTransform[] rigModel = new JointTransform[Rig.JointCount];
        int[] sources = new int[Skeleton.JointCount];
        Array.Fill(sources, -1);
        for (int joint = 0; joint < rigModel.Length; joint++)
        {
            int parent = Rig.Parents[joint];
            rigModel[joint] = Rig.Rest[joint];
            if (parent >= 0)
            {
                rigModel[joint] = JointTransform.Combine(rigModel[parent], Rig.Rest[joint]);
            }

            int target = _joints[joint];
            if (target >= 0)
            {
                sources[target] = joint;
            }
        }

        ReadOnlySpan<int> parents = Skeleton.Parents;
        ReadOnlySpan<JointTransform> skeletonRest = Skeleton.RestPose;
        JointTransform[] model = new JointTransform[Skeleton.JointCount];
        JointTransform[] rest = new JointTransform[model.Length];
        for (int joint = 0; joint < model.Length; joint++)
        {
            int parent = parents[joint];
            int source = sources[joint];
            if (source >= 0)
            {
                model[joint] = rigModel[source];
            }
            else if (parent >= 0)
            {
                model[joint] = JointTransform.Combine(model[parent], skeletonRest[joint]);
            }
            else
            {
                model[joint] = skeletonRest[joint];
            }

            rest[joint] = model[joint];
            if (parent >= 0)
            {
                JointTransform inverse = model[parent].Inverse();
                rest[joint] = JointTransform.Combine(inverse, model[joint]);
            }
        }

        return rest;
    }

    /// <summary>
    /// Writes each rig joint's skin transform: in <paramref name="joints"/> two float4s, the rotation, then half the translation
    /// times it; in <paramref name="scales"/>, when it is not empty, the scale.
    /// </summary>
    /// <param name="model">The pose in model space, one transform per skeleton joint.</param>
    public void ToSkin(ReadOnlySpan<JointTransform> model, Span<JointTransform> skins, Span<Vector4> joints, Span<Vector4> scales)
    {
        ReadOnlySpan<JointTransform> inverseBinds = Rig.InverseBinds;
        for (int joint = 0; joint < _joints.Length; joint++)
        {
            int target = _joints[joint];
            JointTransform skin = JointTransform.Identity;
            if (target >= 0)
            {
                skin = JointTransform.Combine(model[target], inverseBinds[joint]);
            }
            else if (_followed[joint] >= 0)
            {
                skin = skins[_followed[joint]];
            }

            skins[joint] = skin;
            DualQuaternion dual = DualQuaternion.Create(skin.Rotation, skin.Translation);
            Quaternion real = dual.Real;
            Quaternion half = dual.Dual;
            joints[joint * 2] = new Vector4(real.X, real.Y, real.Z, real.W);
            joints[(joint * 2) + 1] = new Vector4(half.X, half.Y, half.Z, half.W);
            if (!scales.IsEmpty)
            {
                scales[joint] = new Vector4(skin.Scale, 0);
            }
        }
    }

    // The nearest ancestor the skeleton has, whose skin a joint the skeleton lacks moves with; -1 for a joint it has, or for none.
    private int FindFollowed(int joint, int target)
    {
        if (target >= 0)
        {
            return -1;
        }

        for (int parent = Rig.Parents[joint]; parent >= 0; parent = Rig.Parents[parent])
        {
            if (_joints[parent] >= 0)
            {
                return parent;
            }
        }

        return -1;
    }
}
