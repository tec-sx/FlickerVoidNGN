using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Numerics;
using System.Text;

using Straylight.Engine.Managers.Graphics.Textures;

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

    public static bool TryRead(ReadOnlySpan<byte> file, List<string> morphs, List<ModelFilePart> parts, out string? problem)
    {
        morphs.Clear();
        parts.Clear();
        Reader reader = new Reader(file);
        if (file.Length < 8 || reader.ReadUInt32() != Magic)
        {
            problem = "not a model file";
            return false;
        }

        int version = reader.ReadInt32();
        if (version != Version)
        {
            problem = "the model file is version " + version + "; the engine reads version " + Version + ". Build the content again";
            return false;
        }

        if (!reader.ReadMorphs(morphs) || !reader.ReadParts(parts))
        {
            problem = reader.Problem;
            return false;
        }

        problem = null;
        return true;
    }

    /// <summary>A cursor over the file that stops at the first thing out of place, keeping why.</summary>
    private ref struct Reader
    {
        private readonly ReadOnlySpan<byte> _file;
        private int _at;

        public Reader(ReadOnlySpan<byte> file)
        {
            _file = file;
            _at = 0;
            Problem = null;
        }

        public string? Problem;

        public bool ReadMorphs(List<string> morphs)
        {
            int count = ReadCount(1);
            for (int index = 0; index < count && Problem == null; index++)
            {
                string name = ReadString();
                morphs.Add(name);
            }

            return Problem == null;
        }

        public bool ReadParts(List<ModelFilePart> parts)
        {
            int count = ReadCount(1);
            for (int index = 0; index < count && Problem == null; index++)
            {
                ModelFilePart part = new ModelFilePart();
                part.VertexCount = ReadCount(VertexSize);
                part.VerticesAt = Skip(part.VertexCount * VertexSize);
                part.IndexCount = ReadCount(sizeof(uint));
                part.IndicesAt = Skip(part.IndexCount * sizeof(uint));
                part.Skinned = ReadBoolean();
                if (part.Skinned)
                {
                    ReadSkin(part);
                }

                part.Morphed = ReadBoolean();
                if (part.Morphed)
                {
                    part.MorphStartCount = ReadCount(sizeof(int));
                    part.MorphStartsAt = Skip(part.MorphStartCount * sizeof(int));
                    part.DeltaCount = ReadCount(DeltaSize);
                    part.DeltasAt = Skip(part.DeltaCount * DeltaSize);
                }

                float red = ReadSingle();
                float green = ReadSingle();
                float blue = ReadSingle();
                float alpha = ReadSingle();
                part.BaseColor = new Vector4(red, green, blue, alpha);
                if (ReadBoolean())
                {
                    ReadTexture(part);
                }

                int nodeCount = ReadCount(1);
                if (Problem == null)
                {
                    part.Nodes = new string[nodeCount];
                    for (int node = 0; node < nodeCount && Problem == null; node++)
                    {
                        part.Nodes[node] = ReadString();
                    }
                }

                CheckPart(part, index);
                parts.Add(part);
            }

            return Problem == null;
        }

        public uint ReadUInt32()
        {
            if (!Has(4))
            {
                return 0;
            }

            uint value = BinaryPrimitives.ReadUInt32LittleEndian(_file.Slice(_at, 4));
            _at += 4;
            return value;
        }

        public int ReadInt32()
        {
            uint value = ReadUInt32();
            return (int)value;
        }

        private void ReadSkin(ModelFilePart part)
        {
            part.Influences = ReadInt32();
            part.Method = (SkinMethod)ReadInt32();
            part.SkinLength = ReadCount(1);
            part.SkinAt = Skip(part.SkinLength);
            part.BlendsLength = 0;
            if (ReadBoolean())
            {
                part.BlendsLength = ReadCount(1);
                part.BlendsAt = Skip(part.BlendsLength);
            }
        }

        private void ReadTexture(ModelFilePart part)
        {
            if (Problem != null)
            {
                return;
            }

            ReadOnlySpan<byte> rest = _file.Slice(_at);
            TextureDescription description;
            string? textureProblem;
            if (!DdsFile.TryRead(rest, out description, out textureProblem))
            {
                Problem = "a part's painting is " + textureProblem;
                return;
            }

            part.TextureAt = _at;
            part.TextureLength = DdsFile.HeaderSize + description.GetDataSize();
            Skip(part.TextureLength);
        }

        // Counts and sizes are checked as they are read, so a broken file stops at its first wrong number.
        private void CheckPart(ModelFilePart part, int index)
        {
            if (Problem != null)
            {
                return;
            }

            if (part.IndexCount % 3 != 0)
            {
                Problem = "part " + index + " has " + part.IndexCount + " indices, which make no whole triangles";
            }
            else if (part.Skinned && part.Influences != 4 && part.Influences != 8)
            {
                Problem = "part " + index + "'s skin takes " + part.Influences + " joints a vertex; 4 or 8 are read";
            }
            else if (part.Skinned && part.SkinLength != part.VertexCount * part.Influences * 3)
            {
                Problem = "part " + index + "'s skin is not as long as its vertices need";
            }
            else if (part.Skinned && part.Method == SkinMethod.Mixed && part.BlendsLength != part.VertexCount)
            {
                Problem = "part " + index + " mixes its skinning methods without a blend byte for each vertex";
            }
            else if (part.Morphed && part.MorphStartCount != part.VertexCount + 1)
            {
                Problem = "part " + index + "'s morph moves don't start once for each vertex";
            }
            else if (part.Morphed && !StartsInOrder(part))
            {
                Problem = "part " + index + "'s morph moves don't start in order within its " + part.DeltaCount + " moves";
            }
        }

        // A shader walks a vertex's moves from its start to the next vertex's, so the starts must rise from 0 to the moves' count.
        private bool StartsInOrder(ModelFilePart part)
        {
            ReadOnlySpan<byte> bytes = _file.Slice(part.MorphStartsAt, part.MorphStartCount * sizeof(int));
            int last = 0;
            for (int at = 0; at < bytes.Length; at += sizeof(int))
            {
                ReadOnlySpan<byte> word = bytes.Slice(at, sizeof(int));
                int start = BinaryPrimitives.ReadInt32LittleEndian(word);
                if (start < last || start > part.DeltaCount)
                {
                    return false;
                }

                last = start;
            }

            return true;
        }

        private float ReadSingle()
        {
            uint bits = ReadUInt32();
            return BitConverter.UInt32BitsToSingle(bits);
        }

        private bool ReadBoolean()
        {
            if (!Has(1))
            {
                return false;
            }

            byte value = _file[_at];
            _at++;
            return value != 0;
        }

        // A count of things each at least itemSize bytes long, which the file must still have room for.
        private int ReadCount(int itemSize)
        {
            int count = ReadInt32();
            if (Problem != null)
            {
                return 0;
            }

            long size = (long)count * itemSize;
            if (count < 0 || size > _file.Length - _at)
            {
                Problem = "it ends before the " + count + " things it says come next";
                return 0;
            }

            return count;
        }

        private int Skip(int length)
        {
            int at = _at;
            if (Has(length))
            {
                _at += length;
            }

            return at;
        }

        // The string as BinaryWriter writes it: its UTF-8 length in 7-bit groups, then its bytes.
        private string ReadString()
        {
            int length = 0;
            int shift = 0;
            while (Problem == null)
            {
                if (!Has(1) || shift > 28)
                {
                    Problem = "a name in it is broken";
                    return string.Empty;
                }

                byte part = _file[_at];
                _at++;
                length |= (part & 0x7F) << shift;
                shift += 7;
                if ((part & 0x80) == 0)
                {
                    break;
                }
            }

            if (Problem != null || !Has(length))
            {
                return string.Empty;
            }

            ReadOnlySpan<byte> bytes = _file.Slice(_at, length);
            _at += length;
            return Encoding.UTF8.GetString(bytes);
        }

        private bool Has(int length)
        {
            if (Problem != null)
            {
                return false;
            }

            if (length < 0 || length > _file.Length - _at)
            {
                Problem = "it ends early";
                return false;
            }

            return true;
        }
    }
}
