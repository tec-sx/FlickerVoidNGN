using System;

using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.Clips;

/// <summary>
/// A clip matched to a body by joint and curve names: the clip's joints the body lacks are left out, the joints the body's
/// skeleton doesn't translate keep the body's own bone lengths, and translated ones are scaled by the ratio of the hips'
/// heights. Made once per clip and body, and shared by every character playing it.
/// </summary>
public sealed class ClipBinding
{
    private readonly int[] _targets;
    private readonly bool[] _translates;
    private readonly int[] _channels;

    public ClipBinding(Clip clip, Body body)
    {
        Clip = clip;
        Body = body;
        Skeleton skeleton = body.Skeleton;
        _targets = new int[clip.Joints.Length];
        _translates = new bool[clip.Joints.Length];
        for (int joint = 0; joint < clip.Joints.Length; joint++)
        {
            int target = skeleton.Find(clip.Joints[joint]);
            _targets[joint] = target;
            _translates[joint] = target >= 0 && skeleton.IsTranslated(target);
        }

        _channels = new int[clip.Curves.Length];
        for (int curve = 0; curve < clip.Curves.Length; curve++)
        {
            _channels[curve] = body.FindChannel(clip.Curves[curve].Name);
        }

        TranslationScale = 1;
        if (clip.ReferenceHeight > 1e-4f && body.Height > 1e-4f)
        {
            TranslationScale = body.Height / clip.ReferenceHeight;
        }
    }

    public readonly Clip Clip;

    public readonly Body Body;

    /// <summary>How much the clip's translations grow or shrink on this body.</summary>
    public readonly float TranslationScale;

    /// <summary>The body's joint each of the clip's joints moves, -1 for none.</summary>
    public ReadOnlySpan<int> Targets => _targets;

    /// <summary>Whether each of the clip's joints moves its target's translation.</summary>
    public ReadOnlySpan<bool> Translates => _translates;

    /// <summary>The body's channel each of the clip's curves writes, -1 for none.</summary>
    public ReadOnlySpan<int> Channels => _channels;
}
