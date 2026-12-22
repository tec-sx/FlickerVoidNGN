using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;

using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Managers.Graphics.Meshes;

/// <summary>
/// Reads a model as the content build bakes it (<c>Name.slmodel</c>), little-endian: its morphs' names, then each part's
/// vertices (position, normal and texture coordinates, 32 bytes), indices, skin, morph moves, colour with its painting as a DDS
/// image, and the names of the nodes it hangs under, innermost first. Reading finds where each part's data lies and copies nothing.
/// </summary>
internal static class ModelFile
{
    public const string Extension = ".slmodel";

    public const uint Magic = 0x444D5646;

    /// <summary>The format's version; the content build writes models again when it changes.</summary>
    public const int Version = 4;

    /// <summary>The bytes of a vertex in the file: position, normal and texture coordinates.</summary>
    public const int VertexSize = 32;

    /// <summary>The bytes of a morph's move of a vertex: the morph's number, then the change of its position and normal.</summary>
    public const int DeltaSize = 28;

    /// <summary>Finds the morphs and parts of a model's file; a damaged one throws <see cref="InvalidDataException"/>.</summary>
    public static void Read(ReadOnlySpan<byte> file, List<string> morphs, List<ModelFilePart> parts)
    {
        morphs.Clear();
        parts.Clear();
        BuiltReader reader = new BuiltReader(file);
        reader.ReadHeader(Magic, Version, "model file");
        int morphCount = reader.ReadCount(1);
        for (int morph = 0; morph < morphCount; morph++)
        {
            string name = reader.ReadText();
            morphs.Add(name);
        }

        int partCount = reader.ReadCount(1);
        for (int index = 0; index < partCount; index++)
        {
            ModelFilePart part = ReadPart(ref reader, file, morphCount);
            string? problem = FindProblem(part);
            if (problem != null)
            {
                throw new InvalidDataException("Part " + index + problem + ".");
            }

            parts.Add(part);
        }
    }

    private static ModelFilePart ReadPart(ref BuiltReader reader, ReadOnlySpan<byte> file, int morphCount)
    {
        ModelFilePart part = new ModelFilePart();
        part.VertexCount = reader.ReadCount(VertexSize);
        part.VerticesAt = reader.Position;
        ReadOnlySpan<byte> vertices = reader.ReadBytes(part.VertexCount * VertexSize);
        BuiltReader.CheckNumbers(MemoryMarshal.Cast<byte, float>(vertices));
        part.IndexCount = reader.ReadCount(sizeof(uint));
        part.IndicesAt = reader.Position;
        reader.ReadBytes(part.IndexCount * sizeof(uint));
        part.Skinned = reader.ReadBool();
        if (part.Skinned)
        {
            ReadSkin(ref reader, part);
        }

        part.Morphed = reader.ReadBool();
        if (part.Morphed)
        {
            ReadMoves(ref reader, part, morphCount);
        }

        float red = reader.ReadNumber();
        float green = reader.ReadNumber();
        float blue = reader.ReadNumber();
        float alpha = reader.ReadNumber();
        part.BaseColor = new Vector4(red, green, blue, alpha);
        if (reader.ReadBool())
        {
            ReadTexture(ref reader, part, file);
        }

        part.Nodes = new string[reader.ReadCount(1)];
        for (int node = 0; node < part.Nodes.Length; node++)
        {
            part.Nodes[node] = reader.ReadText();
        }

        return part;
    }

    private static void ReadSkin(ref BuiltReader reader, ModelFilePart part)
    {
        part.Influences = reader.ReadInt();
        part.Method = (SkinMethod)reader.ReadInt();
        part.SkinLength = reader.ReadCount(1);
        part.SkinAt = reader.Position;
        reader.ReadBytes(part.SkinLength);
        if (reader.ReadBool())
        {
            part.BlendsLength = reader.ReadCount(1);
            part.BlendsAt = reader.Position;
            reader.ReadBytes(part.BlendsLength);
        }
    }

    // A shader walks a vertex's moves from its start to the next vertex's, so the starts must rise from 0 to the moves' count, and
    // it looks up the weight of each move's morph, which must be there.
    private static void ReadMoves(ref BuiltReader reader, ModelFilePart part, int morphCount)
    {
        part.MorphStartCount = reader.ReadCount(sizeof(int));
        part.MorphStartsAt = reader.Position;
        ReadOnlySpan<byte> startBytes = reader.ReadBytes(part.MorphStartCount * sizeof(int));
        part.DeltaCount = reader.ReadCount(DeltaSize);
        part.DeltasAt = reader.Position;
        ReadOnlySpan<byte> moves = reader.ReadBytes(part.DeltaCount * DeltaSize);
        ReadOnlySpan<int> starts = MemoryMarshal.Cast<byte, int>(startBytes);
        int last = 0;
        for (int index = 0; index < starts.Length; index++)
        {
            if (starts[index] < last || starts[index] > part.DeltaCount)
            {
                throw new InvalidDataException("A part's morph moves don't start in order within its " + part.DeltaCount + " moves.");
            }

            last = starts[index];
        }

        for (int at = 0; at < moves.Length; at += DeltaSize)
        {
            int morph = MemoryMarshal.Read<int>(moves.Slice(at));
            if ((uint)morph >= (uint)morphCount)
            {
                throw new InvalidDataException("A part's morph moves name morph " + morph + " of " + morphCount + ".");
            }

            ReadOnlySpan<byte> numbers = moves.Slice(at + sizeof(int), DeltaSize - sizeof(int));
            BuiltReader.CheckNumbers(MemoryMarshal.Cast<byte, float>(numbers));
        }
    }

    private static void ReadTexture(ref BuiltReader reader, ModelFilePart part, ReadOnlySpan<byte> file)
    {
        ReadOnlySpan<byte> rest = file.Slice(reader.Position);
        TextureDescription description;
        string? problem;
        if (!DdsFile.TryRead(rest, out description, out problem))
        {
            throw new InvalidDataException("A part's painting is damaged: " + problem + ".");
        }

        part.TextureAt = reader.Position;
        part.TextureLength = DdsFile.HeaderSize + description.GetDataSize();
        reader.ReadBytes(part.TextureLength);
    }

    /// <summary>What of the part does not belong together, as the end of a sentence about it; null when all does.</summary>
    private static string? FindProblem(ModelFilePart part)
    {
        if (part.IndexCount % 3 != 0)
        {
            return " has " + part.IndexCount + " indices, which make no whole triangles";
        }

        if (part.Skinned && part.Influences != 4 && part.Influences != 8)
        {
            return "'s skin takes " + part.Influences + " joints a vertex; 4 or 8 are read";
        }

        if (part.Skinned && part.SkinLength != part.VertexCount * part.Influences * 3)
        {
            return "'s skin is not as long as its vertices need";
        }

        if (part.Skinned && part.Method == SkinMethod.Mixed && part.BlendsLength != part.VertexCount)
        {
            return " mixes its skinning methods without a blend byte for each vertex";
        }

        if (part.Morphed && part.MorphStartCount != part.VertexCount + 1)
        {
            return "'s morph moves don't start once for each vertex";
        }

        return null;
    }
}
