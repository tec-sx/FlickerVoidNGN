using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

using Straylight.Framework.Gameplay.Animation.Clips;

namespace Straylight.Framework.Gameplay.Animation.Skeletons;

/// <summary>Reads and writes a rig as the content build bakes it (<c>Name.fvrig</c>): its joints, their reach, its morphs, its skeleton, then its takes, little-endian.</summary>
public static class RigFile
{
    private const uint Magic = 0x47495246;
    /// <summary>The format's version; the importers that write it build again when it changes.</summary>
    public const int Version = 5;

    public static void Write(Rig rig, Stream stream)
    {
        using BinaryWriter writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        writer.Write(Magic);
        writer.Write(Version);
        writer.Write(rig.JointCount);
        for (int joint = 0; joint < rig.JointCount; joint++)
        {
            writer.Write(rig.Names[joint]);
            writer.Write(rig.Parents[joint]);
        }

        WriteTransforms(writer, rig.Rest);
        WriteTransforms(writer, rig.InverseBinds);
        for (int joint = 0; joint < rig.JointCount; joint++)
        {
            float radius = joint < rig.Radii.Length ? rig.Radii[joint] : 0;
            writer.Write(radius);
        }

        writer.Write(rig.Morphs.Length);
        foreach (string morph in rig.Morphs)
        {
            writer.Write(morph);
        }

        writer.Write(rig.Skeleton);
        writer.Write(rig.Takes.Length);
        writer.Flush();
        foreach (Clip take in rig.Takes)
        {
            ClipBinary.Write(take, stream);
        }
    }

    public static Rig Read(Stream stream)
    {
        using BinaryReader reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
        if (reader.ReadUInt32() != Magic)
        {
            throw new InvalidDataException("Not a rig.");
        }

        int version = reader.ReadInt32();
        if (version != Version)
        {
            throw new InvalidDataException("The rig is version " + version + "; this engine reads version " + Version + ". Build the content again.");
        }

        int jointCount = reader.ReadInt32();
        string[] names = new string[jointCount];
        int[] parents = new int[jointCount];
        for (int joint = 0; joint < jointCount; joint++)
        {
            names[joint] = reader.ReadString();
            parents[joint] = reader.ReadInt32();
        }

        JointTransform[] rest = ReadTransforms(reader, jointCount);
        JointTransform[] inverseBinds = ReadTransforms(reader, jointCount);
        float[] radii = new float[jointCount];
        for (int joint = 0; joint < jointCount; joint++)
        {
            radii[joint] = reader.ReadSingle();
        }

        string[] morphs = new string[reader.ReadInt32()];
        for (int morph = 0; morph < morphs.Length; morph++)
        {
            morphs[morph] = reader.ReadString();
        }

        string skeleton = reader.ReadString();
        int takeCount = reader.ReadInt32();
        Clip[] takes = new Clip[takeCount];
        for (int take = 0; take < takeCount; take++)
        {
            takes[take] = ClipBinary.Read(stream);
        }

        return new Rig { Names = names, Parents = parents, Rest = rest, InverseBinds = inverseBinds, Radii = radii, Morphs = morphs, Takes = takes, Skeleton = skeleton };
    }

    private static void WriteTransforms(BinaryWriter writer, JointTransform[] transforms)
    {
        ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(transforms.AsSpan());
        writer.Write(bytes);
    }

    private static JointTransform[] ReadTransforms(BinaryReader reader, int count)
    {
        JointTransform[] transforms = new JointTransform[count];
        Span<byte> bytes = MemoryMarshal.AsBytes(transforms.AsSpan());
        reader.BaseStream.ReadExactly(bytes);
        return transforms;
    }
}
