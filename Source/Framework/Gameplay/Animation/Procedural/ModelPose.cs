using System;
using System.Numerics;

using Straylight.Framework.Gameplay.Animation.Poses;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.Procedural;

/// <summary>
/// A pose seen in the skeleton's space for the procedural nodes: read from a pose's joints in their parents, changed joint by joint
/// in the skeleton's space, each change written back into the pose's own joints and carried down to the joints below.
/// </summary>
public sealed class ModelPose
{
    private readonly int[] _parents;
    private readonly JointTransform[] _model;
    private PoseBuffer? _local;

    public ModelPose(Skeleton skeleton)
    {
        _parents = skeleton.Parents.ToArray();
        _model = new JointTransform[skeleton.JointCount];
    }

    public int JointCount
    {
        get
        {
            return _model.Length;
        }
    }

    public ReadOnlySpan<int> Parents => _parents;

    /// <summary>The pose being changed, in the joints' parents.</summary>
    public PoseBuffer Local
    {
        get
        {
            return _local ?? throw new InvalidOperationException("Read a pose first.");
        }
    }

    public JointTransform this[int joint]
    {
        get
        {
            return _model[joint];
        }
    }

    /// <summary>Places every joint of the pose in the skeleton's space; later changes write into <paramref name="local"/>.</summary>
    public void Read(PoseBuffer local)
    {
        _local = local;
        PoseMath.ToModel(local, _parents, _model);
    }

    public Vector3 GetPosition(int joint)
    {
        return _model[joint].Translation;
    }

    public Quaternion GetRotation(int joint)
    {
        return _model[joint].Rotation;
    }

    /// <summary>Turns the joint to <paramref name="rotation"/> in the skeleton's space, carrying the joints below with it.</summary>
    public void SetRotation(int joint, Quaternion rotation)
    {
        int parent = _parents[joint];
        Quaternion parentRotation = Quaternion.Identity;
        if (parent >= 0)
        {
            parentRotation = _model[parent].Rotation;
        }

        Quaternion back = Quaternion.Conjugate(parentRotation);
        Quaternion local = Quaternion.Normalize(back * rotation);
        PoseBuffer pose = Local;
        pose.RotationX[joint] = local.X;
        pose.RotationY[joint] = local.Y;
        pose.RotationZ[joint] = local.Z;
        pose.RotationW[joint] = local.W;
        Refresh(joint);
    }

    /// <summary>Turns the joint by <paramref name="turn"/>, a rotation in the skeleton's space about the joint itself.</summary>
    public void Rotate(int joint, Quaternion turn)
    {
        Quaternion rotation = turn * _model[joint].Rotation;
        Quaternion normalized = Quaternion.Normalize(rotation);
        SetRotation(joint, normalized);
    }

    /// <summary>Moves the joint to <paramref name="position"/> in the skeleton's space, carrying the joints below with it.</summary>
    public void SetPosition(int joint, Vector3 position)
    {
        int parent = _parents[joint];
        Vector3 local = position;
        if (parent >= 0)
        {
            JointTransform inverse = _model[parent].Inverse();
            local = inverse.TransformPoint(position);
        }

        PoseBuffer pose = Local;
        pose.TranslationX[joint] = local.X;
        pose.TranslationY[joint] = local.Y;
        pose.TranslationZ[joint] = local.Z;
        Refresh(joint);
    }

    /// <summary>Places the joint and every joint after it again from the pose; joints come after their parents.</summary>
    private void Refresh(int joint)
    {
        PoseBuffer pose = Local;
        for (int index = joint; index < _model.Length; index++)
        {
            int parent = _parents[index];
            if (index != joint && !Descends(index, joint))
            {
                continue;
            }

            JointTransform local = pose.GetJoint(index);
            if (parent < 0)
            {
                _model[index] = local;
            }
            else
            {
                _model[index] = JointTransform.Combine(_model[parent], local);
            }
        }
    }

    private bool Descends(int joint, int ancestor)
    {
        int parent = _parents[joint];
        while (parent > ancestor)
        {
            parent = _parents[parent];
        }

        return parent == ancestor;
    }
}
