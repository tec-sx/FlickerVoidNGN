using System.Numerics;

using FlickerVoid.EngineLegacy.Graphics.Textures;
using FlickerVoid.EngineLegacy.Rendering.Materials;
using FlickerVoid.EngineLegacy.Rendering.Meshes;

namespace FlickerVoid.EngineLegacy.Rendering.Tests;

/// <summary>
/// Builds models as the content build bakes them: a quad facing +Z, wound clockwise, with a base color and an optional
/// texture, and optionally skinned, every vertex to the same joints, which a test poses through the palette.
/// </summary>
internal sealed class TestModelBuilder
{
    private float _size = 1;
    private Vector4 _baseColor = Vector4.One;
    private DdsImage? _texture;
    private int[]? _joints;
    private float[] _weights = [];
    private SkinMethod _method;
    private string[] _nodes = [];
    private readonly List<(string Name, Vector3 Delta)> _morphs = [];

    /// <summary>Covers the square from -size to size in X and Y, with uvs from the top left.</summary>
    public TestModelBuilder WithQuad(float size)
    {
        _size = size;
        return this;
    }

    public TestModelBuilder WithBaseColor(Vector4 color)
    {
        _baseColor = color;
        return this;
    }

    /// <summary>A 2x1 texture, uncompressed so its texels stay exact: red, then blue.</summary>
    public TestModelBuilder WithRedBlueTexture()
    {
        byte[] texels = [255, 0, 0, 255, 0, 0, 255, 255];
        _texture = new DdsImage(2, 1, PixelFormat.Rgba8UNormSrgb, 1, texels);
        return this;
    }

    /// <summary>Skins every vertex fully to the second of two joints.</summary>
    public TestModelBuilder WithSecondJoint()
    {
        return WithJoints([1, 0, 0, 0], [1, 0, 0, 0], SkinMethod.DualQuaternion);
    }

    /// <summary>
    /// Skins every vertex to the same joints by the same weights, 4 or 8 of them, blended by the method; a mixed part blends
    /// half and half.
    /// </summary>
    public TestModelBuilder WithJoints(int[] joints, float[] weights, SkinMethod method)
    {
        _joints = joints;
        _weights = weights;
        _method = method;
        return this;
    }

    /// <summary>Names the glTF node the part was read from, as a level of detail's is named (<c>Sign_LOD1</c>).</summary>
    public TestModelBuilder WithNode(string name)
    {
        _nodes = [name];
        return this;
    }

    /// <summary>Adds a morph of the model, named <paramref name="name"/>, moving every vertex of a skinned quad by <paramref name="delta"/> at full weight.</summary>
    public TestModelBuilder WithMorph(string name, Vector3 delta)
    {
        _morphs.Add((name, delta));
        return this;
    }

    public ModelData Build()
    {
        MeshVertex[] vertices =
        [
            new(new Vector3(-_size, -_size, 0), Vector3.UnitZ, new Vector2(0, 1)),
            new(new Vector3(_size, -_size, 0), Vector3.UnitZ, new Vector2(1, 1)),
            new(new Vector3(_size, _size, 0), Vector3.UnitZ, new Vector2(1, 0)),
            new(new Vector3(-_size, _size, 0), Vector3.UnitZ, new Vector2(0, 0)),
        ];
        uint[] indices = [0, 2, 1, 0, 3, 2];
        MaterialData material = new(_baseColor, _texture);
        MeshPart part = new(vertices, indices, material) { Nodes = _nodes };
        if (_joints is null)
        {
            return new ModelData([part]);
        }

        int influences = _joints.Length;
        int[] joints = new int[vertices.Length * influences];
        float[] weights = new float[vertices.Length * influences];
        for (int vertex = 0; vertex < vertices.Length; vertex++)
        {
            _joints.CopyTo(joints, vertex * influences);
            _weights.CopyTo(weights, vertex * influences);
        }

        SkinData packed = SkinData.Pack(influences, joints, weights);
        byte[]? blends = null;
        if (_method == SkinMethod.Mixed)
        {
            blends = [.. Enumerable.Repeat((byte)128, vertices.Length)];
        }

        SkinData skin = packed with { Method = _method, Blends = blends };
        MeshPart skinned = part with { Skin = skin, Morphs = BuildMorphs(vertices.Length) };
        string[] morphs = [.. _morphs.Select(static morph => morph.Name)];
        return new ModelData([skinned]) { Morphs = morphs };
    }

    // Every vertex's run holds each morph in turn.
    private MorphData? BuildMorphs(int vertexCount)
    {
        if (_morphs.Count == 0)
        {
            return null;
        }

        int[] starts = new int[vertexCount + 1];
        List<MorphDelta> deltas = [];
        for (int vertex = 0; vertex < vertexCount; vertex++)
        {
            starts[vertex] = deltas.Count;
            for (int morph = 0; morph < _morphs.Count; morph++)
            {
                deltas.Add(new MorphDelta(morph, _morphs[morph].Delta, Vector3.Zero));
            }
        }

        starts[vertexCount] = deltas.Count;
        return new MorphData(starts, [.. deltas]);
    }
}
