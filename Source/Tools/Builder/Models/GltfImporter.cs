using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;

using FlickerVoid.Tools.Builder.Textures;
using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Skeletons;
using Straylight.Engine.Managers.Graphics.Textures;
using FlickerVoid.Tools.Builder.Formats;
using SkinMethod = Straylight.Engine.Managers.Graphics.Meshes.SkinMethod;

using SharpGLTF.Memory;
using SharpGLTF.Schema2;
using SharpGLTF.Validation;

using GltfAnimation = SharpGLTF.Schema2.Animation;

namespace FlickerVoid.Tools.Builder.Models;

/// <summary>
/// Reads glTF models into mesh parts, one per primitive, with each node's transform baked in and the names of the nodes it hangs
/// from. Skinned meshes stay in their bind pose with up to 8 joints and weights a vertex (<c>JOINTS_0</c> and <c>JOINTS_1</c>),
/// their joints numbered as the model's rig orders them, each after its parent, and their morph targets kept as the moves of
/// the vertices each moves, by the model's morphs (<see cref="GltfMorphs"/>); the rig and the model's animations, as takes with
/// their morph weights as curves, are read apart (<see cref="ImportRig"/>). A model has at most one skin. Textures are
/// compressed to BC7.
/// </summary>
public static class GltfImporter
{
    /// <summary>The custom property naming the creation part a node belongs to, written by the editor's export and kept by Blender.</summary>
    public const string PartProperty = "fv_part";

    /// <summary>
    /// The custom property of a skinned mesh's node or mesh choosing how its joints blend: <c>dualQuaternion</c> (the default),
    /// <c>linear</c>, or <c>mixed</c>, which takes each vertex's choice from <see cref="SkinBlendAttribute"/>.
    /// </summary>
    public const string SkinningProperty = "fv_skinning";

    /// <summary>The vertex attribute of a mixed skin: 1 blends the vertex as dual quaternions, 0 linearly, between them both.</summary>
    public const string SkinBlendAttribute = "_SKIN_BLEND";

    // The squared move below which a target leaves a vertex where it is: a thousandth of a millimetre.
    private const float MorphThreshold = 1e-12f;

    public static ModelData Load(string path)
    {
        ModelRoot model = Open(path);
        return Import(model);
    }

    /// <summary>
    /// Reads a model, putting right what exporters often get a little wrong rather than refusing it, such as weights that don't
    /// add up to one, which the skin scales back anyway.
    /// </summary>
    public static ModelRoot Open(string path)
    {
        ReadSettings settings = new() { Validation = ValidationMode.TryFix };
        return ModelRoot.Load(path, settings);
    }

    /// <summary>
    /// The full paths of the files a model is read from: the model itself and, for a .gltf, the buffers and images its JSON
    /// names by relative URI (embedded data URIs are skipped).
    /// </summary>
    public static IReadOnlyList<string> FindFiles(string path)
    {
        string fullPath = Path.GetFullPath(path);
        List<string> files = [fullPath];
        string extension = Path.GetExtension(fullPath);
        if (!extension.Equals(".gltf", StringComparison.OrdinalIgnoreCase))
        {
            return files;
        }

        string folder = Path.GetDirectoryName(fullPath)!;
        using FileStream stream = File.OpenRead(fullPath);
        using JsonDocument document = JsonDocument.Parse(stream);
        AddUris(document.RootElement, "buffers", folder, files);
        AddUris(document.RootElement, "images", folder, files);
        return files;
    }

    /// <summary>
    /// The model's meshes as <paramref name="settings"/> ask (their normals and size), its file's normals kept without them; their
    /// base colour images compressed through <paramref name="textures"/> when given, else anew.
    /// </summary>
    public static ModelData Import(ModelRoot model, ModelImportSettings? settings = null, TextureCache? textures = null)
    {
        settings ??= new ModelImportSettings();
        if (model.LogicalSkins.Count > 1)
        {
            throw new NotSupportedException($"The model has {model.LogicalSkins.Count} skins; only one is supported.");
        }

        int[]? remap = null;
        if (model.LogicalSkins.Count == 1)
        {
            GltfRig rig = new(model.LogicalSkins[0]);
            remap = rig.Remap;
        }

        List<string> morphs = GltfMorphs.Collect(model);
        List<MeshPart> parts = [];
        Matrix4x4 scale = Matrix4x4.CreateScale(settings.Scale);
        IEnumerable<Node> nodes = Node.Flatten(model.DefaultScene);
        foreach (Node node in nodes)
        {
            if (node.Mesh is null)
            {
                continue;
            }

            // glTF places skinned meshes by their joints alone, ignoring the node's own transform.
            int[]? skin = null;
            int[] targets = [];
            Matrix4x4 world = node.WorldMatrix * scale;
            if (node.Skin is not null)
            {
                skin = remap;
                world = scale;
                string[] targetNames = GltfMorphs.Name(node.Mesh);
                targets = [.. targetNames.Select(name => morphs.IndexOf(name))];
            }

            SkinMethod method = ReadSkinMethod(node);
            IReadOnlyList<string> names = GetNames(node);
            foreach (MeshPrimitive primitive in node.Mesh.Primitives)
            {
                MeshPart? part = ImportPrimitive(primitive, world, skin, targets, method, settings, textures);
                if (part is not null)
                {
                    parts.Add(part with { Nodes = names });
                }
            }
        }

        return new ModelData(parts) { Morphs = morphs };
    }

    /// <summary>
    /// The model's rig, sized and posed on the skeleton <paramref name="settings"/> name, with its animations but those they skip as
    /// takes compressed with <paramref name="options"/> (the defaults without), or null for a model without a skin.
    /// </summary>
    public static Rig? ImportRig(ModelRoot model, ClipOptions? options = null, ModelImportSettings? settings = null)
    {
        if (model.LogicalSkins.Count == 0)
        {
            return null;
        }

        settings ??= new ModelImportSettings();
        GltfRig rig = new(model.LogicalSkins[0]) { Scale = settings.Scale };
        options ??= new ClipOptions();
        HashSet<string> skipped = new(settings.SkippedTakes, StringComparer.Ordinal);
        List<GltfAnimation> kept = [.. model.LogicalAnimations.Where(animation => IsKept(animation, skipped))];
        Rig made = rig.ToRig(kept, options);
        return made.WithSkeleton(settings.Skeleton);
    }

    private static bool IsKept(GltfAnimation animation, HashSet<string> skipped)
    {
        string name = GltfRig.NameOf(animation);
        return !skipped.Contains(name);
    }

    /// <summary>
    /// The named animation of a skinned model, or its first for none, sampled at the rate its keys were made at and sized by
    /// <paramref name="scale"/>; throws <see cref="InvalidDataException"/> when the model has no skin or no such animation.
    /// </summary>
    public static RawClip ImportTake(ModelRoot model, string? take, float scale = 1)
    {
        if (model.LogicalSkins.Count == 0)
        {
            throw new InvalidDataException("The model has no skin to animate.");
        }

        GltfAnimation? animation = null;
        if (take is null)
        {
            animation = model.LogicalAnimations.FirstOrDefault();
        }
        else
        {
            animation = model.LogicalAnimations.FirstOrDefault(candidate => GltfRig.NameOf(candidate) == take);
        }

        if (animation is null)
        {
            string named = take ?? "any";
            throw new InvalidDataException($"The model has no {named} animation.");
        }

        GltfRig rig = new(model.LogicalSkins[0]) { Scale = scale };
        return rig.Sample(animation);
    }

    /// <summary>The node's name and those of the nodes it hangs under, innermost first, each node's <c>fv_part</c> property standing for its name.</summary>
    private static IReadOnlyList<string> GetNames(Node node)
    {
        List<string> names = [];
        for (Node? current = node; current is not null; current = current.VisualParent)
        {
            string name = ReadString(current.Extras, PartProperty) ?? current.Name ?? string.Empty;
            names.Add(name);
        }

        return names;
    }

    /// <summary>
    /// Returns null for primitives without triangles, such as lines and points. A skinned primitive's targets are the model's
    /// morphs <paramref name="targets"/> names.
    /// </summary>
    private static MeshPart? ImportPrimitive(MeshPrimitive primitive, Matrix4x4 world, int[]? remap, int[] targets, SkinMethod method, ModelImportSettings settings, TextureCache? textures)
    {
        uint[] indices = ImportIndices(primitive, world);
        if (indices.Length == 0)
        {
            return null;
        }

        MeshVertex[] vertices = ImportVertices(primitive, world);
        bool hasNormals = primitive.GetVertexAccessor("NORMAL") is not null;

        // Normals made anew give vertices of their own, so each records the vertex it came from, whose skin it takes.
        int[]? sources = null;
        switch (settings.Normals)
        {
            case ModelNormals.Import when hasNormals:
                break;
            case ModelNormals.Smooth:
                (vertices, indices, sources) = MeshNormals.Smooth(vertices, indices, settings.SmoothingAngle);
                break;
            default:
                // glTF asks for flat normals where a primitive has none.
                (vertices, indices, sources) = MeshNormals.Flatten(vertices, indices);
                break;
        }

        MaterialData material = ImportMaterial(primitive.Material, textures);
        SkinData? skin = null;
        MorphData? morphs = null;
        if (remap is not null)
        {
            skin = ImportSkin(primitive, remap, method, sources);
            morphs = ImportMorphs(primitive, targets, vertices.Length, sources, settings.Scale);
        }

        return new MeshPart(vertices, indices, material) { Skin = skin, Morphs = morphs };
    }

    /// <summary>
    /// How the primitive's targets move each vertex, as the model's morphs <paramref name="targets"/> names, leaving out the
    /// vertices a target doesn't move; with <paramref name="sources"/>, those of the vertex each vertex was made from. Null when
    /// no target moves a vertex.
    /// </summary>
    private static MorphData? ImportMorphs(MeshPrimitive primitive, int[] targets, int vertexCount, int[]? sources, float scale)
    {
        int targetCount = Math.Min(primitive.MorphTargetsCount, targets.Length);
        if (targetCount == 0)
        {
            return null;
        }

        IAccessorArray<Vector3>?[] positions = new IAccessorArray<Vector3>?[targetCount];
        IAccessorArray<Vector3>?[] normals = new IAccessorArray<Vector3>?[targetCount];
        for (int target = 0; target < targetCount; target++)
        {
            IReadOnlyDictionary<string, Accessor> accessors = primitive.GetMorphTargetAccessors(target);
            positions[target] = accessors.GetValueOrDefault("POSITION")?.AsVector3Array();
            normals[target] = accessors.GetValueOrDefault("NORMAL")?.AsVector3Array();
        }

        int[] starts = new int[vertexCount + 1];
        List<MorphDelta> deltas = [];
        for (int vertex = 0; vertex < vertexCount; vertex++)
        {
            starts[vertex] = deltas.Count;
            int source = sources is null ? vertex : sources[vertex];
            for (int target = 0; target < targetCount; target++)
            {
                Vector3 position = positions[target]?[source] ?? Vector3.Zero;
                Vector3 normal = normals[target]?[source] ?? Vector3.Zero;
                if (position.LengthSquared() <= MorphThreshold && normal.LengthSquared() <= MorphThreshold)
                {
                    continue;
                }

                deltas.Add(new MorphDelta(targets[target], position * scale, normal));
            }
        }

        starts[vertexCount] = deltas.Count;
        if (deltas.Count == 0)
        {
            return null;
        }

        return new MorphData(starts, [.. deltas]);
    }

    /// <summary>
    /// The primitive's joints, numbered as the rig orders them, and weights: 8 a vertex with a second set, 4 without; with
    /// <paramref name="sources"/>, those of the vertex each vertex was made from.
    /// </summary>
    private static SkinData ImportSkin(MeshPrimitive primitive, int[] remap, SkinMethod method, int[]? sources)
    {
        IAccessorArray<Vector4> firstJoints = primitive.GetVertexAccessor("JOINTS_0").AsVector4Array();
        IAccessorArray<Vector4> firstWeights = primitive.GetVertexAccessor("WEIGHTS_0").AsVector4Array();
        Accessor? secondJointAccessor = primitive.GetVertexAccessor("JOINTS_1");
        Accessor? secondWeightAccessor = primitive.GetVertexAccessor("WEIGHTS_1");
        IAccessorArray<Vector4>? secondJoints = secondJointAccessor?.AsVector4Array();
        IAccessorArray<Vector4>? secondWeights = secondWeightAccessor?.AsVector4Array();
        int influences = 4;
        if (secondJoints is not null && secondWeights is not null)
        {
            influences = 8;
        }

        int vertexCount = sources?.Length ?? firstJoints.Count;
        int[] joints = new int[vertexCount * influences];
        float[] weights = new float[vertexCount * influences];
        for (int vertex = 0; vertex < vertexCount; vertex++)
        {
            int source = sources is null ? vertex : sources[vertex];
            int start = vertex * influences;
            Span<int> vertexJoints = joints.AsSpan(start, influences);
            Span<float> vertexWeights = weights.AsSpan(start, influences);
            Write(firstJoints[source], firstWeights[source], remap, vertexJoints, vertexWeights);
            if (influences == 8)
            {
                Write(secondJoints![source], secondWeights![source], remap, vertexJoints[4..], vertexWeights[4..]);
            }
        }

        SkinData skin = SkinData.Pack(influences, joints, weights);
        if (method != SkinMethod.Mixed)
        {
            return skin with { Method = method };
        }

        Accessor? blendAccessor = primitive.GetVertexAccessor(SkinBlendAttribute);
        if (blendAccessor is null)
        {
            return skin;
        }

        IAccessorArray<float> blends = blendAccessor.AsScalarArray();
        byte[] bytes = new byte[vertexCount];
        for (int vertex = 0; vertex < vertexCount; vertex++)
        {
            int source = sources is null ? vertex : sources[vertex];
            float blend = Math.Clamp(blends[source], 0, 1);
            bytes[vertex] = (byte)MathF.Round(blend * 255);
        }

        return skin with { Method = SkinMethod.Mixed, Blends = bytes };
    }

    private static void Write(Vector4 sourceJoints, Vector4 sourceWeights, int[] remap, Span<int> joints, Span<float> weights)
    {
        joints[0] = RemapJoint(sourceJoints.X, remap);
        joints[1] = RemapJoint(sourceJoints.Y, remap);
        joints[2] = RemapJoint(sourceJoints.Z, remap);
        joints[3] = RemapJoint(sourceJoints.W, remap);
        weights[0] = sourceWeights.X;
        weights[1] = sourceWeights.Y;
        weights[2] = sourceWeights.Z;
        weights[3] = sourceWeights.W;
    }

    private static int RemapJoint(float joint, int[] remap)
    {
        int index = (int)joint;
        if (index < 0 || index >= remap.Length)
        {
            return 0;
        }

        return remap[index];
    }

    /// <summary>How the node's skin blends, from its <see cref="SkinningProperty"/> or its mesh's; dual quaternions without one.</summary>
    private static SkinMethod ReadSkinMethod(Node node)
    {
        string? value = ReadString(node.Extras, SkinningProperty) ?? ReadString(node.Mesh?.Extras, SkinningProperty);
        if (value is null)
        {
            return SkinMethod.DualQuaternion;
        }

        if (!Enum.TryParse(value, ignoreCase: true, out SkinMethod method))
        {
            throw new InvalidDataException($"The node {node.Name} asks for {value} skinning; it takes dualQuaternion, linear or mixed.");
        }

        return method;
    }

    private static string? ReadString(JsonNode? extras, string property)
    {
        if (extras is JsonObject values && values[property] is JsonValue value && value.TryGetValue(out string? text))
        {
            return text;
        }

        return null;
    }

    private static MeshVertex[] ImportVertices(MeshPrimitive primitive, Matrix4x4 world)
    {
        IAccessorArray<Vector3> positions = primitive.GetVertexAccessor("POSITION").AsVector3Array();
        Accessor? normalAccessor = primitive.GetVertexAccessor("NORMAL");
        Accessor? uvAccessor = primitive.GetVertexAccessor("TEXCOORD_0");
        IAccessorArray<Vector3>? normals = normalAccessor?.AsVector3Array();
        IAccessorArray<Vector2>? uvs = uvAccessor?.AsVector2Array();

        Matrix4x4.Invert(world, out Matrix4x4 inverse);
        Matrix4x4 normalMatrix = Matrix4x4.Transpose(inverse);

        MeshVertex[] vertices = new MeshVertex[positions.Count];
        for (int index = 0; index < vertices.Length; index++)
        {
            Vector3 position = Vector3.Transform(positions[index], world);
            Vector3 normal = Vector3.Zero;
            if (normals is not null)
            {
                Vector3 transformed = Vector3.TransformNormal(normals[index], normalMatrix);
                normal = Vector3.Normalize(transformed);
            }

            Vector2 uv = Vector2.Zero;
            if (uvs is not null)
            {
                uv = uvs[index];
            }

            vertices[index] = new MeshVertex(position, normal, uv);
        }

        return vertices;
    }

    /// <summary>glTF winds front faces counter-clockwise and the engine clockwise, so triangles turn round unless the transform mirrors them already.</summary>
    private static uint[] ImportIndices(MeshPrimitive primitive, Matrix4x4 world)
    {
        bool mirrored = world.GetDeterminant() < 0;
        List<uint> indices = [];
        foreach ((int a, int b, int c) in primitive.GetTriangleIndices())
        {
            if (mirrored)
            {
                indices.AddRange([(uint)a, (uint)b, (uint)c]);
            }
            else
            {
                indices.AddRange([(uint)a, (uint)c, (uint)b]);
            }
        }

        return [.. indices];
    }

    private static MaterialData ImportMaterial(Material? material, TextureCache? textures)
    {
        MaterialChannel? channel = material?.FindChannel("BaseColor");
        if (channel is null)
        {
            return new MaterialData(Vector4.One, null);
        }

        DdsImage? texture = null;
        Image? image = channel.Value.Texture?.PrimaryImage;
        if (image is not null)
        {
            MemoryImage content = image.Content;
            byte[] encoded = content.Content.ToArray();
            if (textures is null)
            {
                texture = TextureCompressor.Compress(encoded);
            }
            else
            {
                texture = textures.Compress(encoded);
            }
        }

        return new MaterialData(channel.Value.Color, texture);
    }

    private static void AddUris(JsonElement root, string arrayName, string folder, List<string> files)
    {
        if (!root.TryGetProperty(arrayName, out JsonElement array))
        {
            return;
        }

        foreach (JsonElement item in array.EnumerateArray())
        {
            if (!item.TryGetProperty("uri", out JsonElement uri))
            {
                continue;
            }

            string? value = uri.GetString();
            if (value is null || value.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string relative = Uri.UnescapeDataString(value);
            string combined = Path.Combine(folder, relative);
            string file = Path.GetFullPath(combined);
            files.Add(file);
        }
    }
}
