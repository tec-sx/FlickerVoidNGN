using System;
using System.Collections.Generic;

using Straylight.Framework.Gameplay.Animation.Poses;

namespace Straylight.Framework.Gameplay.Animation.Skeletons;

/// <summary>
/// A character's body on a skeleton: the rest pose of its own proportions, which clips keep the bone lengths of, its height
/// at the hips, which scales the clips' translations, and the names of its pose's float channels. Shared by every character
/// of the same model.
/// </summary>
public sealed class Body
{
    private readonly JointTransform[] _rest;
    private readonly string[] _channels;

    /// <summary>A body of the skeleton's own proportions, or of <paramref name="rest"/>, with the named channels.</summary>
    public Body(Skeleton skeleton, JointTransform[]? rest = null, IReadOnlyList<string>? channels = null)
    {
        Skeleton = skeleton;
        _rest = rest ?? skeleton.RestPose.ToArray();
        if (channels is null)
        {
            _channels = Array.Empty<string>();
        }
        else
        {
            _channels = new string[channels.Count];
            for (int i = 0; i < channels.Count; i++)
            {
                _channels[i] = channels[i];
            }
        }

        RestPose = new PoseBuffer(skeleton.JointCount, _channels.Length);
        RestPose.SetPose(_rest);
        int height = Skeleton.FindHeightJoint(skeleton.Names, skeleton.Parents);
        Height = skeleton.JointCount == 0 ? 0 : MeasureHeight(height);
    }

    public readonly Skeleton Skeleton;

    public ReadOnlySpan<JointTransform> Rest => _rest;

    /// <summary>The rest pose as a buffer, which poses start from; never written.</summary>
    public readonly PoseBuffer RestPose;

    /// <summary>The height of the hips at rest, in the body's space.</summary>
    public readonly float Height;

    public IReadOnlyList<string> Channels => _channels;

    /// <summary>The channel's index, or -1.</summary>
    public int FindChannel(string name)
    {
        return Array.IndexOf(_channels, name);
    }

    /// <summary>A new pose of the body's joints and channels, at rest.</summary>
    public PoseBuffer CreatePose()
    {
        PoseBuffer pose = new PoseBuffer(Skeleton.JointCount, _channels.Length);
        pose.CopyFrom(RestPose);
        return pose;
    }

    private float MeasureHeight(int joint)
    {
        JointTransform placed = _rest[joint];
        for (int parent = Skeleton.Parents[joint]; parent >= 0; parent = Skeleton.Parents[parent])
        {
            placed = JointTransform.Combine(_rest[parent], placed);
        }

        return placed.Translation.Y;
    }
}
