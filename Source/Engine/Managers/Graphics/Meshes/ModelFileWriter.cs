using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;

namespace Straylight.Engine.Managers.Graphics.Meshes;

/// <summary>
/// Writes a model file as the content build bakes it (<c>Name.fvmodel</c>), for models a program or a test makes in code: its
/// morphs' names, then each part's vertices, indices, skin, morph moves, colour, painting and nodes. A part's normals default to
/// straight up and its texture coordinates to its positions' x and z.
/// </summary>
public sealed class ModelFileWriter
{
    /// <summary>The format's version written; an older one is for tests of what the table does with stale files.</summary>
    public int Version = ModelFile.Version;

    private readonly List<string> _morphs = new List<string>();
    private readonly List<Part> _parts = new List<Part>();

    public ModelFileWriter Morph(string name)
    {
        _morphs.Add(name);
        return this;
    }

    /// <summary>A part of these positions and indices, under the nodes named, innermost first; fill the rest of it on the part returned.</summary>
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
        using MemoryStream stream = new MemoryStream();
        Write(stream);
        return stream.ToArray();
    }

    public void Write(Stream stream)
    {
        using BinaryWriter writer = new BinaryWriter(stream, Encoding.UTF8, true);
        writer.Write(ModelFile.Magic);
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
    }

    private static void WritePart(BinaryWriter writer, Part part)
    {
        writer.Write(part.Positions.Length);
        for (int vertex = 0; vertex < part.Positions.Length; vertex++)
        {
            Vector3 position = part.Positions[vertex];
            Vector3 normal = Vector3.UnitY;
            if (part.Normals != null)
            {
                normal = part.Normals[vertex];
            }

            Vector2 coordinates = new Vector2(position.X, position.Z);
            if (part.Coordinates != null)
            {
                coordinates = part.Coordinates[vertex];
            }

            writer.Write(position.X);
            writer.Write(position.Y);
            writer.Write(position.Z);
            writer.Write(normal.X);
            writer.Write(normal.Y);
            writer.Write(normal.Z);
            writer.Write(coordinates.X);
            writer.Write(coordinates.Y);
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

    /// <summary>
    /// One part: its vertices and triangles, its skin (<see cref="Influences"/> joints and weights a vertex: that many 16-bit joint
    /// numbers, then that many weights of a byte each), its blend method, its morphs' moves, its colour and its painting (a DDS file).
    /// </summary>
    public sealed class Part
    {
        public Vector3[] Positions = Array.Empty<Vector3>();
        public uint[] Indices = Array.Empty<uint>();
        public string[] Nodes = Array.Empty<string>();

        /// <summary>One a vertex; null points every normal straight up.</summary>
        public Vector3[]? Normals;

        /// <summary>One a vertex; null takes each position's x and z.</summary>
        public Vector2[]? Coordinates;

        public Vector4 Color = Vector4.One;
        public byte[]? Texture;
        public int Influences = 4;
        public int Method;
        public byte[]? Skin;
        public byte[]? Blends;
        public int[]? MorphStarts;
        public List<Delta> Deltas = new List<Delta>();
    }

    /// <summary>A morph's move of one vertex.</summary>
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
