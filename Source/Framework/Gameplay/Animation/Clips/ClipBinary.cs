using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.Clips;

/// <summary>Reads and writes compressed clips, as the content build writes them into <c>Name.slclip.bin</c> and a rig's takes, little-endian.</summary>
public static class ClipBinary
{
    /// <summary>What the content build adds to a <c>.slclip</c> file's name for the clip it builds.</summary>
    public const string BuiltSuffix = ".bin";

    private const uint Magic = 0x504C4346;

    // The bytes the shortest of each takes: a text of no letters and a number; a segment's three empty lists and four numbers.
    private const int LeastJointBytes = 5;
    private const int LeastSegmentBytes = 32;

    /// <summary>The format's version; the importers that write it build again when it changes.</summary>
    public const int Version = 3;

    public static void Write(Clip clip, Stream stream)
    {
        using BinaryWriter writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        writer.Write(Magic);
        writer.Write(Version);
        writer.Write(clip.Name);
        writer.Write(clip.FrameRate);
        writer.Write(clip.FrameCount);
        writer.Write(clip.Loop);
        writer.Write((int)clip.RootMotion);
        writer.Write(clip.Joints.Length);
        for (int joint = 0; joint < clip.Joints.Length; joint++)
        {
            writer.Write(clip.Joints[joint]);
            writer.Write(clip.Parents[joint]);
        }

        WriteArray<JointTransform>(writer, clip.SourceRest);
        writer.Write(clip.ReferenceHeight);
        WriteArray<TrackKind>(writer, clip.Kinds);
        WriteArray<float>(writer, clip.Constants);
        WriteArray<ClipTrack>(writer, clip.Tracks);
        WriteArray<float>(writer, clip.RangeMinimum);
        WriteArray<float>(writer, clip.RangeExtent);
        writer.Write(clip.Segments.Length);
        foreach (ClipSegment segment in clip.Segments)
        {
            writer.Write(segment.StartFrame);
            writer.Write(segment.FrameCount);
            WriteArray<byte>(writer, segment.Bits);
            WriteArray<byte>(writer, segment.Ranges);
            WriteArray<int>(writer, segment.TrackOffsets);
            writer.Write(segment.FrameBits);
            writer.Write(segment.DataOffset);
        }

        WriteArray<byte>(writer, clip.Data);
        writer.Write(clip.RootFrames is not null);
        if (clip.RootFrames is not null)
        {
            WriteArray<JointTransform>(writer, clip.RootFrames);
        }

        writer.Write(clip.Speed);
        writer.Write(clip.TurnRate);
        writer.Write(clip.Slope);
        writer.Write(clip.Events.Length);
        foreach (ClipEvent clipEvent in clip.Events)
        {
            writer.Write(clipEvent.Name);
            writer.Write(clipEvent.Time);
        }

        writer.Write(clip.Warps.Length);
        foreach (ClipWarp warp in clip.Warps)
        {
            writer.Write(warp.Joint);
            writer.Write(warp.Target);
            writer.Write(warp.From);
            writer.Write(warp.To);
            writer.Write((int)warp.Channels);
        }

        writer.Write(clip.Curves.Length);
        foreach (ClipCurve curve in clip.Curves)
        {
            writer.Write(curve.Name);
            WriteArray<float>(writer, curve.Values);
            WriteArray<int>(writer, curve.Frames);
        }

        writer.Write(clip.Tags.Length);
        foreach (string tag in clip.Tags)
        {
            writer.Write(tag);
        }
    }

    /// <summary>The clip's length in seconds, read from its header alone, as a list of clips shows it.</summary>
    public static float ReadDuration(Stream stream)
    {
        byte[] bytes = BuiltReader.ReadAll(stream);
        BuiltReader reader = new BuiltReader(bytes);
        reader.ReadHeader(Magic, Version, "clip");
        reader.ReadText();
        float frameRate = reader.ReadNumber();
        int frameCount = reader.ReadInt();
        return (frameCount - 1) / frameRate;
    }

    /// <summary>Reads a clip and checks that all in it belongs together, as sampling it trusts what it says; a damaged one throws <see cref="InvalidDataException"/>.</summary>
    public static Clip Read(Stream stream)
    {
        byte[] bytes = BuiltReader.ReadAll(stream);
        BuiltReader reader = new BuiltReader(bytes);
        return Read(ref reader);
    }

    /// <summary>Reads a clip that lies in another file, as a rig's takes do.</summary>
    internal static Clip Read(ref BuiltReader reader)
    {
        reader.ReadHeader(Magic, Version, "clip");
        string name = reader.ReadText();
        float frameRate = reader.ReadNumber();
        int frameCount = reader.ReadInt();
        bool loop = reader.ReadBool();
        RootMotionMode rootMotion = (RootMotionMode)reader.ReadInt();
        int jointCount = reader.ReadCount(LeastJointBytes);
        string[] joints = new string[jointCount];
        int[] parents = new int[jointCount];
        for (int joint = 0; joint < jointCount; joint++)
        {
            joints[joint] = reader.ReadText();
            parents[joint] = reader.ReadInt();
        }

        JointTransform[] sourceRest = reader.ReadNumbers<JointTransform>();
        float referenceHeight = reader.ReadNumber();
        TrackKind[] kinds = reader.ReadArray<TrackKind>();
        float[] constants = reader.ReadNumbers<float>();
        ClipTrack[] tracks = reader.ReadArray<ClipTrack>();
        float[] minimum = reader.ReadNumbers<float>();
        float[] extent = reader.ReadNumbers<float>();
        ClipSegment[] segments = new ClipSegment[reader.ReadCount(LeastSegmentBytes)];
        for (int index = 0; index < segments.Length; index++)
        {
            ClipSegment segment = new ClipSegment();
            segment.StartFrame = reader.ReadInt();
            segment.FrameCount = reader.ReadInt();
            segment.Bits = reader.ReadArray<byte>();
            segment.Ranges = reader.ReadArray<byte>();
            segment.TrackOffsets = reader.ReadArray<int>();
            segment.FrameBits = reader.ReadInt();
            segment.DataOffset = reader.ReadLong();
            segments[index] = segment;
        }

        byte[] data = reader.ReadArray<byte>();
        JointTransform[]? rootFrames = null;
        if (reader.ReadBool())
        {
            rootFrames = reader.ReadNumbers<JointTransform>();
        }

        float speed = reader.ReadNumber();
        float turnRate = reader.ReadNumber();
        float slope = reader.ReadNumber();
        ClipEvent[] events = new ClipEvent[reader.ReadCount(LeastJointBytes)];
        for (int index = 0; index < events.Length; index++)
        {
            string eventName = reader.ReadText();
            float time = reader.ReadNumber();
            events[index] = new ClipEvent(eventName, time);
        }

        ClipWarp[] warps = new ClipWarp[reader.ReadCount(LeastJointBytes)];
        for (int index = 0; index < warps.Length; index++)
        {
            string joint = reader.ReadText();
            string target = reader.ReadText();
            float from = reader.ReadNumber();
            float to = reader.ReadNumber();
            WarpChannels channels = (WarpChannels)reader.ReadInt();
            warps[index] = new ClipWarp(joint, target, from, to, channels);
        }

        ClipCurve[] curves = new ClipCurve[reader.ReadCount(LeastJointBytes)];
        for (int index = 0; index < curves.Length; index++)
        {
            string curveName = reader.ReadText();
            float[] values = reader.ReadNumbers<float>();
            int[] frames = reader.ReadArray<int>();
            curves[index] = new ClipCurve(curveName, values) { Frames = frames };
        }

        string[] tags = new string[reader.ReadCount(1)];
        for (int index = 0; index < tags.Length; index++)
        {
            tags[index] = reader.ReadText();
        }

        Clip clip = new Clip
        {
            Name = name,
            FrameRate = frameRate,
            FrameCount = frameCount,
            Loop = loop,
            RootMotion = rootMotion,
            Joints = joints,
            Parents = parents,
            SourceRest = sourceRest,
            ReferenceHeight = referenceHeight,
            Kinds = kinds,
            Constants = constants,
            Tracks = tracks,
            RangeMinimum = minimum,
            RangeExtent = extent,
            Segments = segments,
            Data = data,
            RootFrames = rootFrames,
            Speed = speed,
            TurnRate = turnRate,
            Slope = slope,
            Events = events,
            Warps = warps,
            Curves = curves,
            Tags = tags,
        };
        ClipCheck.Check(clip);
        for (int index = 0; index < segments.Length; index++)
        {
            segments[index].Prepare(minimum, extent);
        }

        return clip;
    }

    private static void WriteArray<T>(BinaryWriter writer, ReadOnlySpan<T> items)
        where T : unmanaged
    {
        writer.Write(items.Length);
        ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(items);
        writer.Write(bytes);
    }
}
