using System.Numerics;
using System.Text.Json.Nodes;

using SharpGLTF;
using SharpGLTF.Animations;
using SharpGLTF.Geometry;
using SharpGLTF.Geometry.VertexTypes;
using SharpGLTF.Materials;
using SharpGLTF.Memory;
using SharpGLTF.Scenes;
using SharpGLTF.Schema2;

using FlickerVoid.Tools.Builder.Models;
using FlickerVoid.EngineLegacy.Rendering.Meshes;

namespace FlickerVoid.Tools.Builder.Tests.Models;

/// <summary>
/// Builds glTF models in memory and imports them: triangles facing +Z, wound counter-clockwise as glTF requires. A moving
/// joint makes the model skinned: a root joint at the origin and a child joint that every vertex follows fully, which an
/// animation called Move slides; eight joints make a chain from the root, every vertex weighted to all of them.
/// </summary>
internal sealed class GltfImporterTestsBuilder
{
    /// <summary>A 2x1 PNG: a red pixel, then a blue one.</summary>
    /// <summary>A 2x1 PNG: a blue pixel, then a red one.</summary>
    public const string BlueRedPng = "iVBORw0KGgoAAAANSUhEUgAAAAIAAAABCAYAAAD0In+KAAAAEElEQVR4nGNgYPj//z+QAAAP+QP9HTMzcAAAAABJRU5ErkJggg==";

    public const string RedBluePng = "iVBORw0KGgoAAAANSUhEUgAAAAIAAAABCAYAAAD0In+KAAAADklEQVR4nGP4z8AAQv8BD/kD/YURmXYAAAAASUVORK5CYII=";

    private readonly List<(Vector3 Position, Vector2 Uv)[]> _triangles = [];
    private Matrix4x4 _nodeTransform = Matrix4x4.Identity;
    private Vector4 _baseColor = Vector4.One;
    private bool _textured;
    private (float Step, Vector3[] Offsets)? _movingJoint;
    private bool _childFirst;
    private bool _eightJoints;
    private string? _skinning;
    private Matrix4x4? _armature;
    private (string Parent, string Child, string? Part)? _nodes;
    private bool _withoutNormals;
    private bool _unnamedTake;
    private ModelImportSettings? _settings;
    private string _jointNamespace = "";
    private float _weightScale = 1;
    private readonly List<(string? Name, Vector3 Corner, Vector3 Delta)> _morphTargets = [];
    private readonly List<(float Time, float[] Weights)> _morphKeys = [];

    public GltfImporterTestsBuilder WithTriangle()
    {
        _triangles.Add([(Vector3.Zero, Vector2.Zero), (Vector3.UnitX, Vector2.UnitX), (Vector3.UnitY, Vector2.UnitY)]);
        return this;
    }

    /// <summary>Adds two triangles covering the square from -size to size in X and Y, facing +Z, with uvs from top left.</summary>
    public GltfImporterTestsBuilder WithQuad(float size)
    {
        (Vector3, Vector2) bottomLeft = (new Vector3(-size, -size, 0), new Vector2(0, 1));
        (Vector3, Vector2) bottomRight = (new Vector3(size, -size, 0), new Vector2(1, 1));
        (Vector3, Vector2) topRight = (new Vector3(size, size, 0), new Vector2(1, 0));
        (Vector3, Vector2) topLeft = (new Vector3(-size, size, 0), new Vector2(0, 0));
        _triangles.Add([bottomLeft, bottomRight, topRight]);
        _triangles.Add([bottomLeft, topRight, topLeft]);
        return this;
    }

    /// <summary>
    /// Adds a roof of two triangles meeting at a ridge along Y a unit up, one sloping down to -X and facing up and left, the
    /// other to +X facing up and right; the ridge's corners are shared, as the glTF welds vertices that agree.
    /// </summary>
    public GltfImporterTestsBuilder WithRoof()
    {
        (Vector3, Vector2) ridgeFront = (new Vector3(0, 0, 1), Vector2.Zero);
        (Vector3, Vector2) ridgeBack = (new Vector3(0, 1, 1), Vector2.Zero);
        _triangles.Add([(new Vector3(-1, 0, 0), Vector2.Zero), ridgeFront, ridgeBack]);
        _triangles.Add([(new Vector3(1, 0, 0), Vector2.Zero), ridgeBack, ridgeFront]);
        return this;
    }

    /// <summary>Leaves the normals out of the model's primitives, as some exporters do.</summary>
    /// <summary>Leaves the moving joint's animation without a name, as some exporters do.</summary>
    public GltfImporterTestsBuilder WithUnnamedTake()
    {
        _unnamedTake = true;
        return this;
    }

    public GltfImporterTestsBuilder WithoutNormals()
    {
        _withoutNormals = true;
        return this;
    }

    /// <summary>Names the moving joint's rig with a namespace before each name, as Mixamo's <c>mixamorig:</c>.</summary>
    public GltfImporterTestsBuilder WithJointNamespace(string prefix)
    {
        _jointNamespace = prefix;
        return this;
    }

    /// <summary>Scales every vertex's weights after they are written, so they no longer add up to one, as some exporters leave them.</summary>
    public GltfImporterTestsBuilder WithWeightsScaledBy(float scale)
    {
        _weightScale = scale;
        return this;
    }

    /// <summary>Imports with these settings, as a model's <c>.slimport</c> file gives them.</summary>
    public GltfImporterTestsBuilder WithSettings(ModelImportSettings settings)
    {
        _settings = settings;
        return this;
    }

    public GltfImporterTestsBuilder WithNodeTransform(Matrix4x4 transform)
    {
        _nodeTransform = transform;
        return this;
    }

    public GltfImporterTestsBuilder WithBaseColor(Vector4 color)
    {
        _baseColor = color;
        return this;
    }

    public GltfImporterTestsBuilder WithRedBlueTexture()
    {
        _textured = true;
        return this;
    }

    /// <summary>Skins the model to a joint that an animation called Move slides from one offset to another.</summary>
    public GltfImporterTestsBuilder WithMovingJoint(Vector3 from, Vector3 to, float seconds)
    {
        return WithMovingJoint(seconds, from, to);
    }

    /// <summary>Skins the model to a joint that an animation called Move slides through the offsets, a key every step.</summary>
    public GltfImporterTestsBuilder WithMovingJoint(float step, params Vector3[] offsets)
    {
        _movingJoint = (step, offsets);
        return this;
    }

    /// <summary>Lists the skin's joints child first, as some exporters do, so the importer has to put the root before it.</summary>
    public GltfImporterTestsBuilder WithJointsChildFirst()
    {
        _childFirst = true;
        return this;
    }

    /// <summary>Skins every vertex to a chain of eight joints, weighted 8, 7 and so on down to 1 along it.</summary>
    public GltfImporterTestsBuilder WithEightJoints()
    {
        _eightJoints = true;
        return this;
    }

    /// <summary>Hangs the moving joint's root under a node that is not a joint, as Blender's armature object.</summary>
    public GltfImporterTestsBuilder WithArmature(Matrix4x4 transform)
    {
        _armature = transform;
        return this;
    }

    /// <summary>Gives the skinned mesh an <c>fv_skinning</c> property.</summary>
    public GltfImporterTestsBuilder WithSkinning(string method)
    {
        _skinning = method;
        return this;
    }

    /// <summary>Hangs the mesh's node, named <paramref name="child"/>, under a node named <paramref name="parent"/>, with an <c>fv_part</c> property when one is given.</summary>
    /// <summary>
    /// Adds a morph target to the skinned mesh moving the corner at <paramref name="corner"/> by <paramref name="delta"/>, named
    /// in the mesh's <c>targetNames</c>, as Blender names shape keys, unless every target's name is null.
    /// </summary>
    public GltfImporterTestsBuilder WithMorphTarget(string? name, Vector3 corner, Vector3 delta)
    {
        _morphTargets.Add((name, corner, delta));
        return this;
    }

    /// <summary>Keys the skinned mesh's morph weights, one a target, in the Move animation at the time.</summary>
    public GltfImporterTestsBuilder WithMorphKey(float time, params float[] weights)
    {
        _morphKeys.Add((time, weights));
        return this;
    }

    public GltfImporterTestsBuilder WithNodes(string parent, string child, string? part = null)
    {
        _nodes = (parent, child, part);
        return this;
    }

    public ModelRoot BuildModel()
    {
        MaterialBuilder material = new("Material");
        if (_textured)
        {
            byte[] png = Convert.FromBase64String(RedBluePng);
            MemoryImage memoryImage = new(png);
            ImageBuilder image = ImageBuilder.From(memoryImage, "RedBlue");
            material.WithBaseColor(image, _baseColor);
        }
        else
        {
            material.WithBaseColor(_baseColor);
        }

        SceneBuilder scene = new();
        if (_eightJoints)
        {
            AddEightJointMesh(scene, material);
        }
        else if (_movingJoint is { } joint)
        {
            NodeBuilder root = new(_jointNamespace + "Root");
            if (_armature is { } armatureTransform)
            {
                NodeBuilder armature = new("Armature") { LocalMatrix = armatureTransform };
                root = armature.CreateNode(_jointNamespace + "Root");
            }

            NodeBuilder moving = root.CreateNode(_jointNamespace + "Moving");
            CurveBuilder<Vector3> curve = moving.UseTranslation("Move");
            for (int key = 0; key < joint.Offsets.Length; key++)
            {
                curve.SetPoint(key * joint.Step, joint.Offsets[key]);
            }

            VertexJoints4 skin = new(1);
            NodeBuilder[] joints = [root, moving];
            if (_childFirst)
            {
                skin = new VertexJoints4(0);
                joints = [moving, root];
            }

            MeshBuilder<VertexPositionNormal, VertexTexture1, VertexJoints4> skinnedMesh = BuildMesh(material, skin);
            SetSkinning(skinnedMesh);
            AddMorphTargets(skinnedMesh);
            InstanceBuilder instance = scene.AddSkinnedMesh(skinnedMesh, Matrix4x4.Identity, joints);
            AddMorphKeys(instance);
        }
        else
        {
            MeshBuilder<VertexPositionNormal, VertexTexture1, VertexEmpty> mesh = BuildMesh(material, default(VertexEmpty));
            if (_nodes is { } nodes)
            {
                NodeBuilder parent = new(nodes.Parent);
                NodeBuilder child = parent.CreateNode(nodes.Child);
                if (nodes.Part is { } part)
                {
                    child.Extras = new JsonObject { ["fv_part"] = part };
                }

                scene.AddRigidMesh(mesh, child);
            }
            else
            {
                scene.AddRigidMesh(mesh, _nodeTransform);
            }
        }

        ModelRoot model = scene.ToGltf2();
        if (_weightScale != 1)
        {
            ScaleWeights(model, _weightScale);
        }

        if (_unnamedTake)
        {
            model.LogicalAnimations[0].Name = null;
        }

        if (_withoutNormals)
        {
            foreach (MeshPrimitive primitive in model.LogicalMeshes.SelectMany(static mesh => mesh.Primitives))
            {
                primitive.SetVertexAccessor("NORMAL", null);
            }
        }

        return model;
    }

    public ModelData BuildData()
    {
        ModelRoot model = BuildModel();
        return GltfImporter.Import(model, _settings);
    }

    public IReadOnlyList<MeshPart> Build()
    {
        ModelData data = BuildData();
        return data.Parts;
    }

    private void AddEightJointMesh(SceneBuilder scene, MaterialBuilder material)
    {
        NodeBuilder[] joints = new NodeBuilder[8];
        joints[0] = new NodeBuilder("Joint0");
        for (int joint = 1; joint < joints.Length; joint++)
        {
            joints[joint] = joints[joint - 1].CreateNode($"Joint{joint}");
        }

        (int Joint, float Weight)[] bindings = [.. Enumerable.Range(0, 8).Select(static joint => (joint, 8f - joint))];
        VertexJoints8 skin = new(bindings);
        MeshBuilder<VertexPositionNormal, VertexTexture1, VertexJoints8> mesh = BuildMesh(material, skin);
        SetSkinning(mesh);
        scene.AddSkinnedMesh(mesh, Matrix4x4.Identity, joints);
    }

    private static void ScaleWeights(ModelRoot model, float scale)
    {
        foreach (MeshPrimitive primitive in model.LogicalMeshes.SelectMany(static mesh => mesh.Primitives))
        {
            IAccessorArray<Vector4> weights = primitive.GetVertexAccessor("WEIGHTS_0").AsVector4Array();
            for (int vertex = 0; vertex < weights.Count; vertex++)
            {
                weights[vertex] *= scale;
            }
        }
    }

    private void SetSkinning(BaseBuilder mesh)
    {
        if (_skinning is not null)
        {
            mesh.Extras = new JsonObject { [GltfImporter.SkinningProperty] = _skinning };
        }
    }

    private void AddMorphTargets<TSkin>(MeshBuilder<VertexPositionNormal, VertexTexture1, TSkin> mesh)
        where TSkin : struct, IVertexSkinning
    {
        for (int target = 0; target < _morphTargets.Count; target++)
        {
            (_, Vector3 corner, Vector3 delta) = _morphTargets[target];
            MorphTargetBuilder<MaterialBuilder, VertexPositionNormal, TSkin, VertexTexture1> morph = mesh.UseMorphTarget(target);
            VertexGeometryDelta moved = new(delta, Vector3.Zero, Vector3.Zero);
            morph.SetVertexDelta(corner, moved);
        }

        if (_morphTargets.All(static target => target.Name is null))
        {
            return;
        }

        JsonArray names = [.. _morphTargets.Select(static target => JsonValue.Create(target.Name))];
        JsonObject extras = mesh.Extras as JsonObject ?? [];
        extras["targetNames"] = names;
        mesh.Extras = extras;
    }

    private void AddMorphKeys(InstanceBuilder instance)
    {
        if (_morphKeys.Count == 0)
        {
            return;
        }

        float[] rest = new float[_morphTargets.Count];
        instance.Content.UseMorphing().SetValue(rest);
        CurveBuilder<ArraySegment<float>> curve = instance.Content.UseMorphing("Move");
        foreach ((float time, float[] weights) in _morphKeys)
        {
            curve.SetPoint(time, new ArraySegment<float>(weights));
        }
    }

    /// <summary>The morph entries of every vertex of the part at the position, one run a vertex.</summary>
    public static IEnumerable<MorphDelta[]> MorphsAt(MeshPart part, Vector3 position)
    {
        MorphData morphs = part.Morphs!;
        for (int vertex = 0; vertex < part.Vertices.Length; vertex++)
        {
            if (part.Vertices[vertex].Position == position)
            {
                yield return morphs.Deltas[morphs.Starts[vertex]..morphs.Starts[vertex + 1]];
            }
        }
    }

    /// <summary>The first triangle's corners in index order.</summary>
    public static MeshVertex[] Corners(MeshPart part)
    {
        return [part.Vertices[part.Indices[0]], part.Vertices[part.Indices[1]], part.Vertices[part.Indices[2]]];
    }

    private MeshBuilder<VertexPositionNormal, VertexTexture1, TSkin> BuildMesh<TSkin>(MaterialBuilder material, TSkin skin)
        where TSkin : struct, IVertexSkinning
    {
        MeshBuilder<VertexPositionNormal, VertexTexture1, TSkin> mesh = new("Mesh");
        PrimitiveBuilder<MaterialBuilder, VertexPositionNormal, VertexTexture1, TSkin> primitive = mesh.UsePrimitive(material);
        foreach ((Vector3 Position, Vector2 Uv)[] triangle in _triangles)
        {
            primitive.AddTriangle(Vertex(triangle[0], skin), Vertex(triangle[1], skin), Vertex(triangle[2], skin));
        }

        return mesh;
    }

    private static VertexBuilder<VertexPositionNormal, VertexTexture1, TSkin> Vertex<TSkin>((Vector3 Position, Vector2 Uv) corner, TSkin skin)
        where TSkin : struct, IVertexSkinning
    {
        VertexPositionNormal geometry = new(corner.Position, Vector3.UnitZ);
        VertexTexture1 material = new(corner.Uv);
        return new VertexBuilder<VertexPositionNormal, VertexTexture1, TSkin>(geometry, material, skin);
    }
}
