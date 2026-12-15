using System;
using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.Clips;

/// <summary>Reads and writes compressed clips, as the content build writes them into <c>Name.slclip.bin</c> and a rig's takes, little-endian.</summary>
public static class ClipBinary
{
    /// <summary>What the content build adds to a <c>.slclip</c> file's name for the clip it builds.</summary>
    public const string BuiltSuffix = ".bin";

    private const uint Magic = 0x504C4346;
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
        using BinaryReader reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
        ReadHeader(reader);
        reader.ReadString();
        float frameRate = reader.ReadSingle();
        int frameCount = reader.ReadInt32();
        return (frameCount - 1) / frameRate;
    }

    public static Clip Read(Stream stream)
    {
        using BinaryReader reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
        ReadHeader(reader);
        string name = reader.ReadString();
        float frameRate = reader.ReadSingle();
        int frameCount = reader.ReadInt32();
        bool loop = reader.ReadBoolean();
        RootMotionMode rootMotion = (RootMotionMode)reader.ReadInt32();
        int jointCount = reader.ReadInt32();
        string[] joints = new string[jointCount];
        int[] parents = new int[jointCount];
        for (int joint = 0; joint < jointCount; joint++)
        {
            joints[joint] = reader.ReadString();
            parents[joint] = reader.ReadInt32();
        }

        JointTransform[] sourceRest = ReadArray<JointTransform>(reader);
        float referenceHeight = reader.ReadSingle();
        TrackKind[] kinds = ReadArray<TrackKind>(reader);
        float[] constants = ReadArray<float>(reader);
        ClipTrack[] tracks = ReadArray<ClipTrack>(reader);
        float[] minimum = ReadArray<float>(reader);
        float[] extent = ReadArray<float>(reader);
        ClipSegment[] segments = new ClipSegment[reader.ReadInt32()];
        for (int index = 0; index < segments.Length; index++)
        {
            segments[index] = new ClipSegment
            {
                StartFrame = reader.ReadInt32(),
                FrameCount = reader.ReadInt32(),
                Bits = ReadArray<byte>(reader),
                Ranges = ReadArray<byte>(reader),
                TrackOffsets = ReadArray<int>(reader),
                FrameBits = reader.ReadInt32(),
                DataOffset = reader.ReadInt64(),
            };
            segments[index].Prepare(minimum, extent);
        }

        byte[] data = ReadArray<byte>(reader);
        JointTransform[]? rootFrames = null;
        if (reader.ReadBoolean())
        {
            rootFrames = ReadArray<JointTransform>(reader);
        }

        float speed = reader.ReadSingle();
        float turnRate = reader.ReadSingle();
        float slope = reader.ReadSingle();
        ClipEvent[] events = new ClipEvent[reader.ReadInt32()];
        for (int index = 0; index < events.Length; index++)
        {
            string eventName = reader.ReadString();
            float time = reader.ReadSingle();
            events[index] = new ClipEvent(eventName, time);
        }

        ClipWarp[] warps = new ClipWarp[reader.ReadInt32()];
        for (int index = 0; index < warps.Length; index++)
        {
            string joint = reader.ReadString();
            string target = reader.ReadString();
            float from = reader.ReadSingle();
            float to = reader.ReadSingle();
            WarpChannels channels = (WarpChannels)reader.ReadInt32();
            warps[index] = new ClipWarp(joint, target, from, to, channels);
        }

        ClipCurve[] curves = new ClipCurve[reader.ReadInt32()];
        for (int index = 0; index < curves.Length; index++)
        {
            string curveName = reader.ReadString();
            float[] values = ReadArray<float>(reader);
            int[] frames = ReadArray<int>(reader);
            curves[index] = new ClipCurve(curveName, values) { Frames = frames };
        }

        string[] tags = new string[reader.ReadInt32()];
        for (int index = 0; index < tags.Length; index++)
        {
            tags[index] = reader.ReadString();
        }

        return new Clip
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
    }

    private static void WriteArray<T>(BinaryWriter writer, ReadOnlySpan<T> items)
        where T : unmanaged
    {
        writer.Write(items.Length);
        ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(items);
        writer.Write(bytes);
    }

    private static T[] ReadArray<T>(BinaryReader reader)
        where T : unmanaged
    {
        int length = reader.ReadInt32();
        T[] items = new T[length];
        Span<byte> bytes = MemoryMarshal.AsBytes(items.AsSpan());
        reader.BaseStream.ReadExactly(bytes);
        return items;
    }

    private static void ReadHeader(BinaryReader reader)
    {
        if (reader.ReadUInt32() != Magic)
        {
            throw new InvalidDataException("Not a clip.");
        }

        int version = reader.ReadInt32();
        if (version != Version)
        {
            throw new InvalidDataException("The clip is version " + version + "; this engine reads version " + Version + ". Build the content again.");
        }
    }
}
