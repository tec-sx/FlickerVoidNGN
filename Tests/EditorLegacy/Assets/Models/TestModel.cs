using System.Numerics;

using SharpGLTF.Animations;
using SharpGLTF.Geometry;
using SharpGLTF.Geometry.VertexTypes;
using SharpGLTF.Materials;
using SharpGLTF.Memory;
using SharpGLTF.Scenes;
using SharpGLTF.Schema2;

namespace FlickerVoid.EditorLegacy.Assets.Tests.Models;

/// <summary>
/// Writes small glTF models for the import tests: parts of triangles under named nodes, a skinned part on a Hips joint and a
/// Spine joint under it, takes that slide the Spine, a material named Painted, untextured or with a 2x1 picture, and normals
/// or none.
/// </summary>
internal sealed class TestModel
{
    /// <summary>A 2x1 PNG: a red pixel, then a blue one.</summary>
    private const string RedBluePng = "iVBORw0KGgoAAAANSUhEUgAAAAIAAAABCAYAAAD0In+KAAAADklEQVR4nGP4z8AAQv8BD/kD/YURmXYAAAAASUVORK5CYII=";

    private readonly List<(string Node, int Triangles)> _parts = [];
    private readonly List<(string Name, float Seconds)> _takes = [];
    private string? _jointNamespace;
    private int _skinnedTriangles;
    private bool _textured;
    private bool _withoutNormals;

    /// <summary>A part of the triangles under a node of the name, such as <c>Body_LOD1</c>.</summary>
    public TestModel WithPart(string node, int triangles)
    {
        _parts.Add((node, triangles));
        return this;
    }

    /// <summary>A part of the triangles skinned to a Hips joint and a Spine under it, their names after the namespace.</summary>
    public TestModel WithJoints(int triangles = 1, string jointNamespace = "")
    {
        _skinnedTriangles = triangles;
        _jointNamespace = jointNamespace;
        return this;
    }

    /// <summary>A take of the name and length that slides the Spine; it needs <see cref="WithJoints"/>.</summary>
    public TestModel WithTake(string name, float seconds)
    {
        _takes.Add((name, seconds));
        return this;
    }

    public TestModel WithTexture()
    {
        _textured = true;
        return this;
    }

    public TestModel WithoutNormals()
    {
        _withoutNormals = true;
        return this;
    }

    public void Write(string fullPath)
    {
        ModelRoot model = Build();
        model.SaveGLB(fullPath);
    }

    private ModelRoot Build()
    {
        MaterialBuilder material = new("Painted");
        if (_textured)
        {
            byte[] png = Convert.FromBase64String(RedBluePng);
            MemoryImage memoryImage = new(png);
            ImageBuilder image = ImageBuilder.From(memoryImage, "RedBlue");
            material.WithBaseColor(image);
        }

        SceneBuilder scene = new();
        foreach ((string node, int triangles) in _parts)
        {
            MeshBuilder<VertexPositionNormal, VertexTexture1, VertexEmpty> mesh = BuildMesh(node, material, triangles, default(VertexEmpty));
            NodeBuilder named = new(node);
            scene.AddRigidMesh(mesh, named);
        }

        if (_jointNamespace is { } prefix)
        {
            NodeBuilder hips = new(prefix + "Hips");
            NodeBuilder spine = hips.CreateNode(prefix + "Spine");
            spine.LocalTransform = new SharpGLTF.Transforms.AffineTransform(null, null, new Vector3(0, 1, 0));
            foreach ((string name, float seconds) in _takes)
            {
                CurveBuilder<Vector3> curve = spine.UseTranslation(name);
                curve.SetPoint(0, new Vector3(0, 1, 0));
                curve.SetPoint(seconds, new Vector3(0, 2, 0));
            }

            VertexJoints4 skin = new(1);
            MeshBuilder<VertexPositionNormal, VertexTexture1, VertexJoints4> mesh = BuildMesh("Skinned", material, _skinnedTriangles, skin);
            scene.AddSkinnedMesh(mesh, Matrix4x4.Identity, hips, spine);
        }

        ModelRoot model = scene.ToGltf2();
        if (_withoutNormals)
        {
            foreach (MeshPrimitive primitive in model.LogicalMeshes.SelectMany(static mesh => mesh.Primitives))
            {
                primitive.SetVertexAccessor("NORMAL", null);
            }
        }

        return model;
    }

    /// <summary>The triangles side by side along X, so none is dropped as a copy of another.</summary>
    private static MeshBuilder<VertexPositionNormal, VertexTexture1, TSkin> BuildMesh<TSkin>(string name, MaterialBuilder material, int triangles, TSkin skin)
        where TSkin : struct, IVertexSkinning
    {
        MeshBuilder<VertexPositionNormal, VertexTexture1, TSkin> mesh = new(name);
        PrimitiveBuilder<MaterialBuilder, VertexPositionNormal, VertexTexture1, TSkin> primitive = mesh.UsePrimitive(material);
        for (int triangle = 0; triangle < triangles; triangle++)
        {
            Vector3 offset = new(triangle * 2, 0, 0);
            primitive.AddTriangle(Vertex(offset, skin), Vertex(offset + Vector3.UnitX, skin), Vertex(offset + Vector3.UnitY, skin));
        }

        return mesh;
    }

    private static VertexBuilder<VertexPositionNormal, VertexTexture1, TSkin> Vertex<TSkin>(Vector3 position, TSkin skin)
        where TSkin : struct, IVertexSkinning
    {
        VertexPositionNormal geometry = new(position, Vector3.UnitZ);
        VertexTexture1 material = new(new Vector2(position.X, position.Y));
        return new VertexBuilder<VertexPositionNormal, VertexTexture1, TSkin>(geometry, material, skin);
    }
}
