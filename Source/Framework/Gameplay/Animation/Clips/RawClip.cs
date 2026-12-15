using System;
using System.Collections.Generic;

using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.Clips;

/// <summary>
/// A clip as the builder reads it, before compression: every joint of its rig in its parent's space at every frame, evenly
/// spaced at the source's frame rate, with its curves sampled at the same frames and its events.
/// </summary>
public sealed class RawClip
{
    public string Name = "";

    public float FrameRate;

    /// <summary>At least one; a looping clip's last frame is where it starts again.</summary>
    public int FrameCount;

    public string[] Joints = Array.Empty<string>();

    /// <summary>Each joint's parent, -1 for a root, always before the joint.</summary>
    public int[] Parents = Array.Empty<int>();

    /// <summary>The rig's rest pose, each joint in its parent's space.</summary>
    public JointTransform[] Rest = Array.Empty<JointTransform>();

    /// <summary>Every joint at every frame, one frame after another.</summary>
    public JointTransform[] Frames = Array.Empty<JointTransform>();

    /// <summary>Named values over time, one per frame each, such as morph weights or a foot's lock.</summary>
    public Dictionary<string, float[]> Curves = new Dictionary<string, float[]>(StringComparer.Ordinal);

    public List<ClipEvent> Events = new List<ClipEvent>();

    public float Duration
    {
        get
        {
            return (FrameCount - 1) / FrameRate;
        }
    }

    public ReadOnlySpan<JointTransform> GetFrame(int frame)
    {
        return Frames.AsSpan(frame * Joints.Length, Joints.Length);
    }
}
