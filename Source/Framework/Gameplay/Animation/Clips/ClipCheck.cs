using System;
using System.IO;
using System.Runtime.InteropServices;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.Clips;

/// <summary>
/// Whether what a read clip says of itself belongs together: its joints after their parents, its lists as long as its joints,
/// tracks and frames ask, every packed value inside its data. A clip that passes is sampled each frame without another look.
/// </summary>
internal static class ClipCheck
{
    /// <summary>Throws <see cref="InvalidDataException"/> for a clip that does not hold together.</summary>
    public static void Check(Clip clip)
    {
        Need(clip.FrameRate > 0 && clip.FrameCount > 0);
        Need(clip.RootMotion >= RootMotionMode.Mover && clip.RootMotion <= RootMotionMode.None);
        int joints = clip.Joints.Length;
        CheckParents(clip.Parents);
        Need(clip.SourceRest.Length == joints && clip.Kinds.Length == joints * 3 && clip.Constants.Length == joints * 10);
        CheckTurns(clip.SourceRest);
        for (int i = 0; i < clip.Kinds.Length; i++)
        {
            Need(clip.Kinds[i] <= TrackKind.Animated);
        }

        CheckTracks(clip);
        CheckSegments(clip);
        if (clip.RootFrames is not null)
        {
            Need(clip.RootFrames.Length == clip.FrameCount);
            CheckTurns(clip.RootFrames);
        }

        for (int i = 0; i < clip.Curves.Length; i++)
        {
            CheckCurve(clip.Curves[i], clip.FrameCount);
        }
    }

    /// <summary>Whether every joint comes after its parent.</summary>
    public static void CheckParents(ReadOnlySpan<int> parents)
    {
        for (int joint = 0; joint < parents.Length; joint++)
        {
            Need(parents[joint] >= -1 && parents[joint] < joint);
        }
    }

    /// <summary>Whether every transform turns some way: a turn of no length makes no place.</summary>
    public static void CheckTurns(ReadOnlySpan<JointTransform> transforms)
    {
        for (int i = 0; i < transforms.Length; i++)
        {
            float length = transforms[i].Rotation.LengthSquared();
            Need(length > 0.25f && length < 4);
        }
    }

    public static void Need(bool holds)
    {
        if (!holds)
        {
            throw new InvalidDataException("The file is damaged: what it says of itself does not hold together.");
        }
    }

    private static void CheckTracks(Clip clip)
    {
        int tracks = clip.Tracks.Length;
        Need(clip.RangeMinimum.Length == tracks * 3 && clip.RangeExtent.Length == tracks * 3);
        for (int track = 0; track < tracks; track++)
        {
            ClipTrack at = clip.Tracks[track];
            Need(at.Joint >= 0 && at.Joint < clip.Joints.Length && at.Part >= TrackPart.Rotation && at.Part <= TrackPart.Scale);
        }
    }

    private static void CheckSegments(Clip clip)
    {
        int tracks = clip.Tracks.Length;
        long dataBits = (long)clip.Data.Length * 8;
        Need(clip.Segments.Length == (clip.FrameCount + Clip.SegmentFrames - 1) / Clip.SegmentFrames);
        for (int index = 0; index < clip.Segments.Length; index++)
        {
            ClipSegment segment = clip.Segments[index];
            Need(segment.StartFrame == index * Clip.SegmentFrames);
            Need(segment.FrameCount == Math.Min(Clip.SegmentFrames, clip.FrameCount - segment.StartFrame));
            Need(segment.Bits.Length == tracks && segment.Ranges.Length == tracks * 6 && segment.TrackOffsets.Length == tracks);
            Need(segment.FrameBits >= 0 && segment.DataOffset >= 0 && segment.DataOffset <= dataBits);

            // The padding after the values lets a read of eight bytes start at any of them.
            Need(segment.DataOffset + ((long)segment.FrameCount * segment.FrameBits) + 64 <= dataBits);
            for (int track = 0; track < tracks; track++)
            {
                int bits = segment.Bits[track];
                int offset = segment.TrackOffsets[track];
                Need(bits <= ClipQuantization.WholeFloat && offset >= 0 && (bits == 0 || (long)offset + (bits * 3) <= segment.FrameBits));
                if (bits == ClipQuantization.WholeFloat)
                {
                    CheckWhole(clip, segment, offset);
                }
            }
        }
    }

    // A track kept as whole floats is read as they are.
    private static void CheckWhole(Clip clip, ClipSegment segment, int offset)
    {
        Span<float> values = stackalloc float[3];
        for (int frame = 0; frame < segment.FrameCount; frame++)
        {
            long position = segment.DataOffset + ((long)frame * segment.FrameBits) + offset;
            for (int part = 0; part < values.Length; part++)
            {
                uint bits = ClipQuantization.Read(clip.Data, position + (part * ClipQuantization.WholeFloat), ClipQuantization.WholeFloat);
                values[part] = BitConverter.UInt32BitsToSingle(bits);
            }

            BuiltReader.CheckNumbers(values);
        }
    }

    private static void CheckCurve(ClipCurve curve, int frameCount)
    {
        if (curve.Frames.Length == 0)
        {
            Need(curve.Values.Length >= frameCount);
            return;
        }

        Need(curve.Frames.Length == curve.Values.Length);
        for (int i = 1; i < curve.Frames.Length; i++)
        {
            Need(curve.Frames[i] > curve.Frames[i - 1]);
        }
    }
}
