using System;
using Straylight.Framework.Gameplay.Animation.Poses;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.Clips;

/// <summary>
/// A clip matched to a body by joint and curve names: the clip's joints the body lacks are left out, the joints the body's
/// skeleton doesn't translate keep the body's own bone lengths, and translated ones are scaled by the ratio of the hips'
/// heights. Made once per clip and body, and shared by every character playing it, with the body's rest pose under the clip's
/// still values, which every pose of it starts from.
/// </summary>
public sealed class ClipBinding
{
    private readonly int[] _targets;
    private readonly bool[] _translates;
    private readonly int[] _trackTargets;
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

        _trackTargets = new int[clip.Tracks.Length];
        for (int track = 0; track < clip.Tracks.Length; track++)
        {
            ClipTrack entry = clip.Tracks[track];
            int target = _targets[entry.Joint];
            if (entry.Part == TrackPart.Translation && !_translates[entry.Joint])
            {
                target = -1;
            }

            _trackTargets[track] = target;
        }

        TranslationScale = 1;
        if (clip.ReferenceHeight > 1e-4f && body.Height > 1e-4f)
        {
            TranslationScale = body.Height / clip.ReferenceHeight;
        }

        Still = body.CreatePose();
        Still.CopyFrom(body.RestPose);
        ClipSampler.WriteConstants(this, Still, ReadOnlySpan<float>.Empty);
    }

    public readonly Clip Clip;

    public readonly Body Body;

    /// <summary>How much the clip's translations grow or shrink on this body.</summary>
    public readonly float TranslationScale;

    /// <summary>The body's rest pose with the clip's still values written over it.</summary>
    public readonly PoseBuffer Still;

    /// <summary>The body's joint each of the clip's joints moves, -1 for none.</summary>
    public ReadOnlySpan<int> Targets => _targets;

    /// <summary>Whether each of the clip's joints moves its target's translation.</summary>
    public ReadOnlySpan<bool> Translates => _translates;

    /// <summary>The body's joint each of the clip's animated tracks writes, -1 for none (a translation the body keeps its own).</summary>
    public ReadOnlySpan<int> TrackTargets => _trackTargets;

    /// <summary>The body's channel each of the clip's curves writes, -1 for none.</summary>
    public ReadOnlySpan<int> Channels => _channels;
}
