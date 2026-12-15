using System;
using System.Numerics;

using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Poses;

namespace Straylight.Framework.Gameplay.Animation.Clips;

/// <summary>
/// Unpacks a compressed clip at a time into a pose of the body it is bound to. Frames are evenly spaced, so the two frames
/// around the time are found by arithmetic, and each frame's values are read in the order they were packed; rotations blend
/// as normalised linear interpolation, the rest linearly.
/// </summary>
public static class ClipSampler
{
    /// <summary>
    /// Writes the clip at <paramref name="time"/> into <paramref name="output"/>, a pose of the binding's body, starting from
    /// the body's rest pose. Joints a non-empty <paramref name="mask"/> weighs at 0 are left at rest and never unpacked.
    /// </summary>
    public static void Sample(ClipBinding binding, float time, PoseBuffer output, ReadOnlySpan<float> mask = default)
    {
        Sample(binding, time, binding.Clip.Loop, output, mask);
    }

    /// <summary>
    /// Writes the clip at <paramref name="time"/> as <see cref="Sample(ClipBinding, float, PoseBuffer, ReadOnlySpan{float})"/>
    /// does, wrapping the time into the clip when <paramref name="loop"/> is set and holding it at its ends when not, whatever the
    /// clip says, as a play told to loop or not does.
    /// </summary>
    public static void Sample(ClipBinding binding, float time, bool loop, PoseBuffer output, ReadOnlySpan<float> mask = default)
    {
        output.CopyFrom(binding.Body.RestPose);
        Clip clip = binding.Clip;
        float position = clip.GetFramePosition(time, loop);
        int first = (int)position;
        int second = Math.Min(first + 1, clip.FrameCount - 1);
        float amount = position - first;
        Target target = new Target(output, binding, mask);
        WriteConstants(clip, target);
        WriteTracks(clip, first, second, amount, target);
        WriteCurves(clip, binding, first, second, amount, output);
    }

    /// <summary>A rotation from its x, y and z, its w rebuilt as the positive root that makes it whole.</summary>
    public static Quaternion Rebuild(float x, float y, float z)
    {
        float rest = 1 - ((x * x) + (y * y) + (z * z));
        float w = MathF.Sqrt(MathF.Max(0, rest));
        Quaternion rotation = new Quaternion(x, y, z, w);
        return Quaternion.Normalize(rotation);
    }

    private static void WriteConstants(Clip clip, Target target)
    {
        ReadOnlySpan<float> constants = clip.Constants;
        for (int joint = 0; joint < clip.Joints.Length; joint++)
        {
            int index = target.Find(joint);
            if (index < 0)
            {
                continue;
            }

            ReadOnlySpan<float> constant = constants.Slice(joint * 10, 10);
            if (clip.GetKind(joint, TrackPart.Rotation) == TrackKind.Constant)
            {
                Quaternion rotation = new Quaternion(constant[0], constant[1], constant[2], constant[3]);
                target.WriteRotation(index, rotation);
            }

            if (clip.GetKind(joint, TrackPart.Translation) == TrackKind.Constant)
            {
                Vector3 translation = new Vector3(constant[4], constant[5], constant[6]);
                target.WriteTranslation(joint, index, translation);
            }

            if (clip.GetKind(joint, TrackPart.Scale) == TrackKind.Constant)
            {
                Vector3 scale = new Vector3(constant[7], constant[8], constant[9]);
                target.WriteScale(index, scale);
            }
        }
    }

    private static void WriteTracks(Clip clip, int first, int second, float amount, Target target)
    {
        ClipSegment firstSegment = clip.Segments[first / Clip.SegmentFrames];
        ClipSegment secondSegment = clip.Segments[second / Clip.SegmentFrames];
        long firstStart = firstSegment.DataOffset + ((long)(first - firstSegment.StartFrame) * firstSegment.FrameBits);
        long secondStart = secondSegment.DataOffset + ((long)(second - secondSegment.StartFrame) * secondSegment.FrameBits);
        ReadOnlySpan<ClipTrack> tracks = clip.Tracks;
        for (int track = 0; track < tracks.Length; track++)
        {
            ClipTrack entry = tracks[track];
            int index = target.Find(entry.Joint);
            if (index < 0)
            {
                continue;
            }

            Vector3 from = Unpack(clip, firstSegment, firstStart, track);
            Vector3 to = Unpack(clip, secondSegment, secondStart, track);
            switch (entry.Part)
            {
                case TrackPart.Rotation:
                    Quaternion start = Rebuild(from.X, from.Y, from.Z);
                    Quaternion end = Rebuild(to.X, to.Y, to.Z);
                    Quaternion rotation = Quaternion.Lerp(start, end, amount);
                    target.WriteRotation(index, rotation);
                    break;
                case TrackPart.Translation:
                    Vector3 translation = Vector3.Lerp(from, to, amount);
                    target.WriteTranslation(entry.Joint, index, translation);
                    break;
                default:
                    Vector3 scale = Vector3.Lerp(from, to, amount);
                    target.WriteScale(index, scale);
                    break;
            }
        }
    }

    private static Vector3 Unpack(Clip clip, ClipSegment segment, long frameStart, int track)
    {
        int bits = segment.Bits[track];
        long position = frameStart + segment.TrackOffsets[track];
        float x = UnpackComponent(clip, segment, position, bits, track, 0);
        float y = UnpackComponent(clip, segment, position + bits, bits, track, 1);
        float z = UnpackComponent(clip, segment, position + (2 * bits), bits, track, 2);
        return new Vector3(x, y, z);
    }

    private static float UnpackComponent(Clip clip, ClipSegment segment, long position, int bits, int track, int component)
    {
        int range = (track * 3) + component;
        uint packed = ClipQuantization.Read(clip.Data, position, bits);
        float segmentMinimum = segment.Ranges[range * 2] / 255f;
        float segmentExtent = segment.Ranges[(range * 2) + 1] / 255f;
        return ClipQuantization.Unpack(packed, bits, clip.RangeMinimum[range], clip.RangeExtent[range], segmentMinimum, segmentExtent);
    }

    private static void WriteCurves(Clip clip, ClipBinding binding, int first, int second, float amount, PoseBuffer output)
    {
        ReadOnlySpan<int> channels = binding.Channels;
        Span<float> values = output.Channels;
        for (int curve = 0; curve < clip.Curves.Length; curve++)
        {
            int channel = channels[curve];
            if (channel < 0)
            {
                continue;
            }

            ClipCurve read = clip.Curves[curve];
            float from = read.ValueAt(first);
            float to = read.ValueAt(second);
            values[channel] = from + ((to - from) * amount);
        }
    }

    /// <summary>The pose being written, with the binding's joint map and the mask.</summary>
    private readonly ref struct Target
    {
        private readonly Span<float> _rotationX;
        private readonly Span<float> _rotationY;
        private readonly Span<float> _rotationZ;
        private readonly Span<float> _rotationW;
        private readonly Span<float> _translationX;
        private readonly Span<float> _translationY;
        private readonly Span<float> _translationZ;
        private readonly Span<float> _scaleX;
        private readonly Span<float> _scaleY;
        private readonly Span<float> _scaleZ;
        private readonly ReadOnlySpan<int> _targets;
        private readonly ReadOnlySpan<bool> _translates;
        private readonly ReadOnlySpan<float> _mask;
        private readonly float _translationScale;

        public Target(PoseBuffer pose, ClipBinding binding, ReadOnlySpan<float> mask)
        {
            _rotationX = pose.RotationX;
            _rotationY = pose.RotationY;
            _rotationZ = pose.RotationZ;
            _rotationW = pose.RotationW;
            _translationX = pose.TranslationX;
            _translationY = pose.TranslationY;
            _translationZ = pose.TranslationZ;
            _scaleX = pose.ScaleX;
            _scaleY = pose.ScaleY;
            _scaleZ = pose.ScaleZ;
            _targets = binding.Targets;
            _translates = binding.Translates;
            _mask = mask;
            _translationScale = binding.TranslationScale;
        }

        /// <summary>The body joint a clip joint writes, or -1 when it has none or the mask leaves it out.</summary>
        public int Find(int joint)
        {
            int index = _targets[joint];
            if (index < 0 || (!_mask.IsEmpty && _mask[index] <= 0))
            {
                return -1;
            }

            return index;
        }

        public void WriteRotation(int index, Quaternion rotation)
        {
            _rotationX[index] = rotation.X;
            _rotationY[index] = rotation.Y;
            _rotationZ[index] = rotation.Z;
            _rotationW[index] = rotation.W;
        }

        public void WriteTranslation(int joint, int index, Vector3 translation)
        {
            if (!_translates[joint])
            {
                return;
            }

            Vector3 scaled = translation * _translationScale;
            _translationX[index] = scaled.X;
            _translationY[index] = scaled.Y;
            _translationZ[index] = scaled.Z;
        }

        public void WriteScale(int index, Vector3 scale)
        {
            _scaleX[index] = scale.X;
            _scaleY[index] = scale.Y;
            _scaleZ[index] = scale.Z;
        }
    }
}
