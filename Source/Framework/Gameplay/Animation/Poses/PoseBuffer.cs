using System;
using System.Numerics;

using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.Poses;

/// <summary>
/// A pose of a skeleton's joints, each in its parent's space, laid out as runs of one value per joint so blends run many
/// joints at once: rotation x, y, z and w, translation x, y and z, scale x, y and z, then the float channels (curves and morph
/// weights). Each run is padded to a whole number of SIMD lanes; padding lanes hold the identity and are never read back.
/// </summary>
public sealed class PoseBuffer
{
    private const int JointRuns = 10;

    private readonly float[] _data;

    public PoseBuffer(int jointCount, int channelCount = 0)
    {
        JointCount = jointCount;
        ChannelCount = channelCount;
        Stride = Pad(jointCount);
        ChannelStride = Pad(channelCount);
        _data = new float[(Stride * JointRuns) + ChannelStride];
        SetIdentity();
    }

    /// <summary>How many floats the SIMD loops take at once: 8, or more where vectors are wider.</summary>
    public static readonly int Lanes = Math.Max(8, Vector<float>.Count);

    public readonly int JointCount;

    public readonly int ChannelCount;

    /// <summary>The length of each joint run, the joint count padded to the lanes.</summary>
    public readonly int Stride;

    public readonly int ChannelStride;

    public Span<float> RotationX
    {
        get
        {
            return Run(0);
        }
    }

    public Span<float> RotationY
    {
        get
        {
            return Run(1);
        }
    }

    public Span<float> RotationZ
    {
        get
        {
            return Run(2);
        }
    }

    public Span<float> RotationW
    {
        get
        {
            return Run(3);
        }
    }

    public Span<float> TranslationX
    {
        get
        {
            return Run(4);
        }
    }

    public Span<float> TranslationY
    {
        get
        {
            return Run(5);
        }
    }

    public Span<float> TranslationZ
    {
        get
        {
            return Run(6);
        }
    }

    public Span<float> ScaleX
    {
        get
        {
            return Run(7);
        }
    }

    public Span<float> ScaleY
    {
        get
        {
            return Run(8);
        }
    }

    public Span<float> ScaleZ
    {
        get
        {
            return Run(9);
        }
    }

    public Span<float> Channels
    {
        get
        {
            return _data.AsSpan(Stride * JointRuns, ChannelStride);
        }
    }

    /// <summary>Every run, joints first, then channels.</summary>
    public Span<float> Data => _data;

    /// <summary>The count rounded up to a whole number of lanes.</summary>
    public static int Pad(int count)
    {
        return (count + Lanes - 1) / Lanes * Lanes;
    }

    public JointTransform GetJoint(int joint)
    {
        Quaternion rotation = new Quaternion(RotationX[joint], RotationY[joint], RotationZ[joint], RotationW[joint]);
        Vector3 translation = new Vector3(TranslationX[joint], TranslationY[joint], TranslationZ[joint]);
        Vector3 scale = new Vector3(ScaleX[joint], ScaleY[joint], ScaleZ[joint]);
        return new JointTransform(rotation, translation, scale);
    }

    public void SetJoint(int joint, in JointTransform transform)
    {
        RotationX[joint] = transform.Rotation.X;
        RotationY[joint] = transform.Rotation.Y;
        RotationZ[joint] = transform.Rotation.Z;
        RotationW[joint] = transform.Rotation.W;
        TranslationX[joint] = transform.Translation.X;
        TranslationY[joint] = transform.Translation.Y;
        TranslationZ[joint] = transform.Translation.Z;
        ScaleX[joint] = transform.Scale.X;
        ScaleY[joint] = transform.Scale.Y;
        ScaleZ[joint] = transform.Scale.Z;
    }

    /// <summary>Sets every joint to its place in <paramref name="pose"/> and every channel to 0.</summary>
    public void SetPose(ReadOnlySpan<JointTransform> pose)
    {
        for (int joint = 0; joint < JointCount; joint++)
        {
            SetJoint(joint, pose[joint]);
        }

        Channels.Clear();
    }

    public void CopyFrom(PoseBuffer source)
    {
        source._data.AsSpan().CopyTo(_data);
    }

    /// <summary>Sets every joint, padding included, to the identity and every channel to 0.</summary>
    public void SetIdentity()
    {
        _data.AsSpan().Clear();
        RotationW.Fill(1);
        ScaleX.Fill(1);
        ScaleY.Fill(1);
        ScaleZ.Fill(1);
    }

    private Span<float> Run(int run)
    {
        return _data.AsSpan(run * Stride, Stride);
    }
}
