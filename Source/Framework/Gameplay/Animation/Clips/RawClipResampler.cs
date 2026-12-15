using System;
using System.Collections.Generic;
using System.Numerics;

using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.Clips;

/// <summary>Samples a raw clip again at fewer frames a second, over the same length, blending the two source frames around each new one.</summary>
public static class RawClipResampler
{
    /// <summary>The clip at <paramref name="rate"/> frames a second; the clip itself when the rate is 0 or no lower than its own.</summary>
    public static RawClip Resample(RawClip raw, int rate)
    {
        if (rate <= 0 || rate >= raw.FrameRate || raw.FrameCount < 2)
        {
            return raw;
        }

        int joints = raw.Joints.Length;
        int count = Math.Max(2, (int)MathF.Round(raw.Duration * rate) + 1);
        float step = raw.Duration / (count - 1);
        JointTransform[] frames = new JointTransform[count * joints];
        Dictionary<string, float[]> curves = new Dictionary<string, float[]>(StringComparer.Ordinal);
        foreach (string name in raw.Curves.Keys)
        {
            curves[name] = new float[count];
        }

        for (int frame = 0; frame < count; frame++)
        {
            float position = Math.Min(frame * step * raw.FrameRate, raw.FrameCount - 1);
            int first = (int)position;
            int second = Math.Min(first + 1, raw.FrameCount - 1);
            float amount = position - first;
            for (int joint = 0; joint < joints; joint++)
            {
                JointTransform from = raw.Frames[(first * joints) + joint];
                JointTransform to = raw.Frames[(second * joints) + joint];
                Quaternion rotation = Quaternion.Slerp(from.Rotation, to.Rotation, amount);
                Vector3 translation = Vector3.Lerp(from.Translation, to.Translation, amount);
                Vector3 scale = Vector3.Lerp(from.Scale, to.Scale, amount);
                frames[(frame * joints) + joint] = new JointTransform(rotation, translation, scale);
            }

            foreach (KeyValuePair<string, float[]> pair in raw.Curves)
            {
                string name = pair.Key;
                float[] values = pair.Value;
                curves[name][frame] = float.Lerp(values[first], values[second], amount);
            }
        }

        // The rate asked for unless rounding to whole frames moved it, so the length stays the source's.
        float frameRate = 1 / step;
        if (MathF.Abs(frameRate - rate) < 1e-3f)
        {
            frameRate = rate;
        }

        return new RawClip
        {
            Name = raw.Name,
            FrameRate = frameRate,
            FrameCount = count,
            Joints = raw.Joints,
            Parents = raw.Parents,
            Rest = raw.Rest,
            Frames = frames,
            Curves = curves,
            Events = raw.Events,
        };
    }
}
