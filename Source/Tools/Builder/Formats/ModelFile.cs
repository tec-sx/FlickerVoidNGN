using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;


using Straylight.Engine.Managers.Graphics.Meshes;
using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Framework.Gameplay.Animation.Clips;

namespace FlickerVoid.Tools.Builder.Formats;

/// <summary>
/// Reads and writes a model as the content build bakes it (<c>Name.slmodel</c>): its morphs' names, then its parts' vertices,
/// indices, skins, morph moves and materials with their textures as DDS images, all little-endian.
/// </summary>
public static class ModelFile
{
    private const uint Magic = 0x444D5646;
    /// <summary>The format's version; the importers that write it build again when it changes.</summary>
    public const int Version = 4;

    public static void Write(ModelData model, Stream stream)
    {
        using BinaryWriter writer = new(stream, Encoding.UTF8, leaveOpen: true);
        writer.Write(Magic);
        writer.Write(Version);
        writer.Write(model.Morphs.Count);
        foreach (string morph in model.Morphs)
        {
            writer.Write(morph);
        }

        writer.Write(model.Parts.Count);
        foreach (MeshPart part in model.Parts)
        {
            WriteArray<MeshVertex>(writer, part.Vertices);
            WriteArray<uint>(writer, part.Indices);
            writer.Write(part.Skin is not null);
            if (part.Skin is not null)
            {
                WriteSkin(writer, part.Skin);
            }

            writer.Write(part.Morphs is not null);
            if (part.Morphs is not null)
            {
                WriteArray<int>(writer, part.Morphs.Starts);
                WriteArray<MorphDelta>(writer, part.Morphs.Deltas);
            }

            WriteMaterial(writer, part.Material);
            writer.Write(part.Nodes.Count);
            foreach (string node in part.Nodes)
            {
                writer.Write(node);
            }
        }
    }

    public static ModelData Read(Stream stream)
    {
        using BinaryReader reader = new(stream, Encoding.UTF8, leaveOpen: true);
        if (reader.ReadUInt32() != Magic)
        {
            throw new InvalidDataException("Not a model file.");
        }

        int version = reader.ReadInt32();
        if (version != Version)
        {
            throw new InvalidDataException($"The model file is version {version}; this engine reads version {Version}. Build the content again.");
        }

        string[] morphs = new string[reader.ReadInt32()];
        for (int morph = 0; morph < morphs.Length; morph++)
        {
            morphs[morph] = reader.ReadString();
        }

        int partCount = reader.ReadInt32();
        List<MeshPart> parts = new(partCount);
        for (int index = 0; index < partCount; index++)
        {
            MeshVertex[] vertices = ReadArray<MeshVertex>(reader);
            uint[] indices = ReadArray<uint>(reader);
            SkinData? skin = null;
            if (reader.ReadBoolean())
            {
                skin = ReadSkin(reader);
            }

            MorphData? moves = null;
            if (reader.ReadBoolean())
            {
                int[] starts = ReadArray<int>(reader);
                MorphDelta[] deltas = ReadArray<MorphDelta>(reader);
                moves = new MorphData(starts, deltas);
            }

            MaterialData material = ReadMaterial(reader);
            string[] nodes = new string[reader.ReadInt32()];
            for (int node = 0; node < nodes.Length; node++)
            {
                nodes[node] = reader.ReadString();
            }

            MeshPart part = new(vertices, indices, material) { Skin = skin, Morphs = moves, Nodes = nodes };
            parts.Add(part);
        }

        return new ModelData(parts) { Morphs = morphs };
    }

    private static void WriteSkin(BinaryWriter writer, SkinData skin)
    {
        writer.Write(skin.Influences);
        writer.Write((int)skin.Method);
        WriteArray<byte>(writer, skin.Data);
        writer.Write(skin.Blends is not null);
        if (skin.Blends is not null)
        {
            WriteArray<byte>(writer, skin.Blends);
        }
    }

    private static SkinData ReadSkin(BinaryReader reader)
    {
        int influences = reader.ReadInt32();
        SkinMethod method = (SkinMethod)reader.ReadInt32();
        byte[] data = ReadArray<byte>(reader);
        byte[]? blends = null;
        if (reader.ReadBoolean())
        {
            blends = ReadArray<byte>(reader);
        }

        return new SkinData(influences, data) { Method = method, Blends = blends };
    }

    private static void WriteMaterial(BinaryWriter writer, MaterialData material)
    {
        Vector4 color = material.BaseColor;
        writer.Write(color.X);
        writer.Write(color.Y);
        writer.Write(color.Z);
        writer.Write(color.W);
        writer.Write(material.BaseColorTexture is not null);
        if (material.BaseColorTexture is not null)
        {
            material.BaseColorTexture.Write(writer.BaseStream);
        }
    }

    private static MaterialData ReadMaterial(BinaryReader reader)
    {
        float red = reader.ReadSingle();
        float green = reader.ReadSingle();
        float blue = reader.ReadSingle();
        float alpha = reader.ReadSingle();
        DdsImage? texture = null;
        if (reader.ReadBoolean())
        {
            texture = DdsImage.Read(reader.BaseStream);
        }

        Vector4 color = new(red, green, blue, alpha);
        return new MaterialData(color, texture);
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
}
