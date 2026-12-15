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
    public required string Name { get; init; }

    public required float FrameRate { get; init; }

    /// <summary>At least one; a looping clip's last frame is where it starts again.</summary>
    public required int FrameCount { get; init; }

    public required string[] Joints { get; init; }

    /// <summary>Each joint's parent, -1 for a root, always before the joint.</summary>
    public required int[] Parents { get; init; }

    /// <summary>The rig's rest pose, each joint in its parent's space.</summary>
    public required JointTransform[] Rest { get; init; }

    /// <summary>Every joint at every frame, one frame after another.</summary>
    public required JointTransform[] Frames { get; init; }

    /// <summary>Named values over time, one per frame each, such as morph weights or a foot's lock.</summary>
    public Dictionary<string, float[]> Curves { get; init; } = new(StringComparer.Ordinal);

    public List<ClipEvent> Events { get; init; } = new List<ClipEvent>();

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
