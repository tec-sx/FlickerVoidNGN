using System;
using System.Buffers.Binary;
using System.Numerics;
using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Poses;

namespace Straylight.Framework.Gameplay.Animation.Clips;

/// <summary>
/// Unpacks a compressed clip at a time into a pose of the body it is bound to. Frames are evenly spaced, so the two frames
/// around the time are found by arithmetic; a pose starts from the binding's still pose, and each animated track's three
/// components come from one read of the packed bits where they fit in it, each scaled and moved by its segment's factors.
/// Rotations blend as normalised linear interpolation, the rest linearly.
/// </summary>
public static class ClipSampler
{
    /// <summary>The most bits a component may take for a track's three to be read in one 64-bit word from any bit of a byte.</summary>
    private const int OneReadBits = 19;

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
        Clip clip = binding.Clip;
        if (mask.IsEmpty)
        {
            output.CopyFrom(binding.Still);
        }
        else
        {
            output.CopyFrom(binding.Body.RestPose);
            WriteConstants(binding, output, mask);
        }

        float position = clip.GetFramePosition(time, loop);
        int first = (int)position;
        int second = Math.Min(first + 1, clip.FrameCount - 1);
        float amount = position - first;
        WriteTracks(binding, first, second, amount, output, mask);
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

    /// <summary>Writes the clip's still values into a pose of the binding's body, but for joints a non-empty mask leaves out.</summary>
    internal static void WriteConstants(ClipBinding binding, PoseBuffer output, ReadOnlySpan<float> mask)
    {
        Clip clip = binding.Clip;
        ReadOnlySpan<float> constants = clip.Constants;
        ReadOnlySpan<int> targets = binding.Targets;
        ReadOnlySpan<bool> translates = binding.Translates;
        float translationScale = binding.TranslationScale;
        for (int joint = 0; joint < clip.Joints.Length; joint++)
        {
            int index = targets[joint];
            if (index < 0 || (!mask.IsEmpty && mask[index] <= 0))
            {
                continue;
            }

            ReadOnlySpan<float> constant = constants.Slice(joint * 10, 10);
            if (clip.GetKind(joint, TrackPart.Rotation) == TrackKind.Constant)
            {
                output.RotationX[index] = constant[0];
                output.RotationY[index] = constant[1];
                output.RotationZ[index] = constant[2];
                output.RotationW[index] = constant[3];
            }

            if (clip.GetKind(joint, TrackPart.Translation) == TrackKind.Constant && translates[joint])
            {
                output.TranslationX[index] = constant[4] * translationScale;
                output.TranslationY[index] = constant[5] * translationScale;
                output.TranslationZ[index] = constant[6] * translationScale;
            }

            if (clip.GetKind(joint, TrackPart.Scale) == TrackKind.Constant)
            {
                output.ScaleX[index] = constant[7];
                output.ScaleY[index] = constant[8];
                output.ScaleZ[index] = constant[9];
            }
        }
    }

    private static void WriteTracks(ClipBinding binding, int first, int second, float amount, PoseBuffer output, ReadOnlySpan<float> mask)
    {
        Clip clip = binding.Clip;
        ClipSegment firstSegment = clip.Segments[first / Clip.SegmentFrames];
        ClipSegment secondSegment = clip.Segments[second / Clip.SegmentFrames];
        long firstStart = firstSegment.DataOffset + ((long)(first - firstSegment.StartFrame) * firstSegment.FrameBits);
        long secondStart = secondSegment.DataOffset + ((long)(second - secondSegment.StartFrame) * secondSegment.FrameBits);
        ReadOnlySpan<ClipTrack> tracks = clip.Tracks;
        ReadOnlySpan<int> targets = binding.TrackTargets;
        ReadOnlySpan<byte> data = clip.Data;
        Span<float> rotationX = output.RotationX;
        Span<float> rotationY = output.RotationY;
        Span<float> rotationZ = output.RotationZ;
        Span<float> rotationW = output.RotationW;
        float keep = 1 - amount;
        float translationScale = binding.TranslationScale;
        for (int track = 0; track < tracks.Length; track++)
        {
            int index = targets[track];
            if (index < 0 || (!mask.IsEmpty && mask[index] <= 0))
            {
                continue;
            }

            Vector3 from = Unpack(data, firstSegment, firstStart, track);
            Vector3 to = Unpack(data, secondSegment, secondStart, track);
            switch (tracks[track].Part)
            {
                case TrackPart.Rotation:
                    float fromW = MathF.Sqrt(MathF.Max(0, 1 - ((from.X * from.X) + (from.Y * from.Y) + (from.Z * from.Z))));
                    float toW = MathF.Sqrt(MathF.Max(0, 1 - ((to.X * to.X) + (to.Y * to.Y) + (to.Z * to.Z))));
                    float dot = (from.X * to.X) + (from.Y * to.Y) + (from.Z * to.Z) + (fromW * toW);
                    float toward = amount;
                    if (dot < 0)
                    {
                        toward = -amount;
                    }

                    float x = (from.X * keep) + (to.X * toward);
                    float y = (from.Y * keep) + (to.Y * toward);
                    float z = (from.Z * keep) + (to.Z * toward);
                    float w = (fromW * keep) + (toW * toward);
                    float length = MathF.Sqrt((x * x) + (y * y) + (z * z) + (w * w));
                    float inverse = 1 / length;
                    rotationX[index] = x * inverse;
                    rotationY[index] = y * inverse;
                    rotationZ[index] = z * inverse;
                    rotationW[index] = w * inverse;
                    break;
                case TrackPart.Translation:
                    Vector3 translation = Vector3.Lerp(from, to, amount) * translationScale;
                    output.TranslationX[index] = translation.X;
                    output.TranslationY[index] = translation.Y;
                    output.TranslationZ[index] = translation.Z;
                    break;
                default:
                    Vector3 scale = Vector3.Lerp(from, to, amount);
                    output.ScaleX[index] = scale.X;
                    output.ScaleY[index] = scale.Y;
                    output.ScaleZ[index] = scale.Z;
                    break;
            }
        }
    }

    /// <summary>A track's three components at a frame: one read of the packed word where they fit in one, else one read each.</summary>
    private static Vector3 Unpack(ReadOnlySpan<byte> data, ClipSegment segment, long frameStart, int track)
    {
        int bits = segment.Bits[track];
        int range = track * 3;
        float[] scales = segment.Scales;
        float[] offsets = segment.Offsets;
        if (bits == 0)
        {
            return new Vector3(offsets[range], offsets[range + 1], offsets[range + 2]);
        }

        long position = frameStart + segment.TrackOffsets[track];
        if (bits <= OneReadBits)
        {
            int start = (int)(position >> 3);
            ulong word = BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(start));
            word >>= (int)(position & 7);
            ulong mask = (1UL << bits) - 1;
            float x = offsets[range] + ((word & mask) * scales[range]);
            float y = offsets[range + 1] + (((word >> bits) & mask) * scales[range + 1]);
            float z = offsets[range + 2] + (((word >> (2 * bits)) & mask) * scales[range + 2]);
            return new Vector3(x, y, z);
        }

        uint packedX = ClipQuantization.Read(data, position, bits);
        uint packedY = ClipQuantization.Read(data, position + bits, bits);
        uint packedZ = ClipQuantization.Read(data, position + (2 * bits), bits);
        if (bits == ClipQuantization.WholeFloat)
        {
            return new Vector3(BitConverter.UInt32BitsToSingle(packedX), BitConverter.UInt32BitsToSingle(packedY), BitConverter.UInt32BitsToSingle(packedZ));
        }

        return new Vector3(offsets[range] + (packedX * scales[range]), offsets[range + 1] + (packedY * scales[range + 1]), offsets[range + 2] + (packedZ * scales[range + 2]));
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
}
