using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;

namespace Straylight.Engine.Managers.Graphics.Tests.Meshes;

/// <summary>Writes model files as the content build bakes them (version 4), for the mesh table to read.</summary>
internal sealed class ModelFileWriter
{
    private readonly List<string> _morphs = new List<string>();
    private readonly List<Part> _parts = new List<Part>();

    public int Version { get; set; } = 4;

    public ModelFileWriter Morph(string name)
    {
        _morphs.Add(name);
        return this;
    }

    /// <summary>A part: positions, normals pointing up and texture coordinates from the position's x and z, under the nodes named, innermost first.</summary>
    public Part Add(Vector3[] positions, uint[] indices, params string[] nodes)
    {
        Part part = new Part();
        part.Positions = positions;
        part.Indices = indices;
        part.Nodes = nodes;
        _parts.Add(part);
        return part;
    }

    public byte[] Write()
    {
        MemoryStream stream = new MemoryStream();
        BinaryWriter writer = new BinaryWriter(stream, Encoding.UTF8);
        writer.Write(0x444D5646u);
        writer.Write(Version);
        writer.Write(_morphs.Count);
        for (int index = 0; index < _morphs.Count; index++)
        {
            writer.Write(_morphs[index]);
        }

        writer.Write(_parts.Count);
        for (int index = 0; index < _parts.Count; index++)
        {
            WritePart(writer, _parts[index]);
        }

        writer.Flush();
        return stream.ToArray();
    }

    private static void WritePart(BinaryWriter writer, Part part)
    {
        writer.Write(part.Positions.Length);
        for (int vertex = 0; vertex < part.Positions.Length; vertex++)
        {
            Vector3 position = part.Positions[vertex];
            writer.Write(position.X);
            writer.Write(position.Y);
            writer.Write(position.Z);
            writer.Write(0f);
            writer.Write(1f);
            writer.Write(0f);
            writer.Write(position.X);
            writer.Write(position.Z);
        }

        writer.Write(part.Indices.Length);
        for (int index = 0; index < part.Indices.Length; index++)
        {
            writer.Write(part.Indices[index]);
        }

        writer.Write(part.Skin != null);
        if (part.Skin != null)
        {
            writer.Write(part.Influences);
            writer.Write(part.Method);
            writer.Write(part.Skin.Length);
            writer.Write(part.Skin);
            writer.Write(part.Blends != null);
            if (part.Blends != null)
            {
                writer.Write(part.Blends.Length);
                writer.Write(part.Blends);
            }
        }

        writer.Write(part.MorphStarts != null);
        if (part.MorphStarts != null)
        {
            writer.Write(part.MorphStarts.Length);
            for (int index = 0; index < part.MorphStarts.Length; index++)
            {
                writer.Write(part.MorphStarts[index]);
            }

            writer.Write(part.Deltas.Count);
            for (int index = 0; index < part.Deltas.Count; index++)
            {
                Delta delta = part.Deltas[index];
                writer.Write(delta.Morph);
                writer.Write(delta.Position.X);
                writer.Write(delta.Position.Y);
                writer.Write(delta.Position.Z);
                writer.Write(0f);
                writer.Write(0f);
                writer.Write(0f);
            }
        }

        writer.Write(part.Color.X);
        writer.Write(part.Color.Y);
        writer.Write(part.Color.Z);
        writer.Write(part.Color.W);
        writer.Write(part.Texture != null);
        if (part.Texture != null)
        {
            writer.Write(part.Texture);
        }

        writer.Write(part.Nodes.Length);
        for (int index = 0; index < part.Nodes.Length; index++)
        {
            writer.Write(part.Nodes[index]);
        }
    }

    public sealed class Part
    {
        public Vector3[] Positions = new Vector3[0];
        public uint[] Indices = new uint[0];
        public string[] Nodes = new string[0];
        public Vector4 Color = Vector4.One;
        public byte[]? Texture;
        public int Influences = 4;
        public int Method;
        public byte[]? Skin;
        public byte[]? Blends;
        public int[]? MorphStarts;
        public List<Delta> Deltas = new List<Delta>();
    }

    public struct Delta
    {
        public int Morph;
        public Vector3 Position;

        public Delta(int morph, Vector3 position)
        {
            Morph = morph;
            Position = position;
        }
    }
}
