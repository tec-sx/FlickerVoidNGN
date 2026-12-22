using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Gameplay.Animation.Clips;

namespace Straylight.Framework.Gameplay.Animation.Skeletons;

/// <summary>Reads and writes a rig as the content build bakes it (<c>Name.slrig</c>): its joints, their reach, its morphs, its skeleton, then its takes, little-endian.</summary>
public static class RigFile
{
    private const uint Magic = 0x47495246;

    // A joint of no name and its parent's number.
    private const int LeastJointBytes = 5;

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

    /// <summary>Reads a rig and its takes; a damaged one throws <see cref="InvalidDataException"/>.</summary>
    public static Rig Read(Stream stream)
    {
        byte[] bytes = BuiltReader.ReadAll(stream);
        BuiltReader reader = new BuiltReader(bytes);
        reader.ReadHeader(Magic, Version, "rig");
        int jointCount = reader.ReadCount(LeastJointBytes);
        string[] names = new string[jointCount];
        int[] parents = new int[jointCount];
        for (int joint = 0; joint < jointCount; joint++)
        {
            names[joint] = reader.ReadText();
            parents[joint] = reader.ReadInt();
        }

        JointTransform[] rest = reader.ReadNumbers<JointTransform>(jointCount);
        JointTransform[] inverseBinds = reader.ReadNumbers<JointTransform>(jointCount);
        float[] radii = reader.ReadNumbers<float>(jointCount);
        ClipCheck.CheckParents(parents);
        ClipCheck.CheckTurns(rest);
        ClipCheck.CheckTurns(inverseBinds);
        for (int joint = 0; joint < jointCount; joint++)
        {
            ClipCheck.Need(radii[joint] >= 0);
        }

        string[] morphs = new string[reader.ReadCount(1)];
        for (int morph = 0; morph < morphs.Length; morph++)
        {
            morphs[morph] = reader.ReadText();
        }

        string skeleton = reader.ReadText();
        Clip[] takes = new Clip[reader.ReadCount(LeastJointBytes)];
        for (int take = 0; take < takes.Length; take++)
        {
            takes[take] = ClipBinary.Read(ref reader);
        }

        return new Rig { Names = names, Parents = parents, Rest = rest, InverseBinds = inverseBinds, Radii = radii, Morphs = morphs, Takes = takes, Skeleton = skeleton };
    }

    private static void WriteTransforms(BinaryWriter writer, JointTransform[] transforms)
    {
        ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(transforms.AsSpan());
        writer.Write(bytes);
    }
}
