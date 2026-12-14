using System.Text.Json.Nodes;

using FlickerVoid.EngineLegacy.Rendering.Meshes;

using SharpGLTF.Schema2;
using SharpGLTF.Validation;

using StbImageSharp;

namespace FlickerVoid.EditorLegacy.Assets.Models;

/// <summary>
/// What a glTF model holds, as the import popup shows it: the triangles drawn at each level of detail its nodes name (as the
/// renderer plans them, <see cref="MeshLods"/>), how many of its parts carry normals, its joints without their namespace
/// (Mixamo's <c>mixamorig:</c>) roots first, its takes and its materials.
/// </summary>
public sealed record ModelFacts
{
    /// <summary>The node property the build names a part by in place of the node's name.</summary>
    private const string PartProperty = "fv_part";

    public static ModelFacts Empty { get; } = new();

    /// <summary>The parts the build makes: each primitive of triangles of each node with a mesh.</summary>
    public int Parts { get; init; }

    public int PartsWithNormals { get; init; }

    /// <summary>The triangles drawn at each level of detail, the finest first; one level when no node names any.</summary>
    public IReadOnlyList<int> Levels { get; init; } = [0];

    /// <summary>The triangles drawn close up, at the finest level.</summary>
    public int Triangles => Levels[0];

    public IReadOnlyList<string> Joints { get; init; } = [];

    public IReadOnlyList<ModelTake> Takes { get; init; } = [];

    public IReadOnlyList<ModelMaterial> Materials { get; init; } = [];

    /// <summary>Reads the model; a file that isn't one throws <see cref="ModelException"/>, <see cref="IOException"/> or <see cref="InvalidDataException"/>.</summary>
    public static ModelFacts Read(string fullPath)
    {
        ReadSettings settings = new() { Validation = ValidationMode.TryFix };
        ModelRoot model = ModelRoot.Load(fullPath, settings);
        List<IReadOnlyList<string>> partNodes = [];
        List<int> partTriangles = [];
        int withNormals = 0;
        IEnumerable<Node> nodes = model.DefaultScene is null ? [] : Node.Flatten(model.DefaultScene);
        foreach (Node node in nodes)
        {
            if (node.Mesh is null)
            {
                continue;
            }

            IReadOnlyList<string> names = GetNames(node);
            foreach (MeshPrimitive primitive in node.Mesh.Primitives)
            {
                // Lines and points, which the build leaves out.
                int triangles = primitive.GetTriangleIndices().Count();
                if (triangles == 0)
                {
                    continue;
                }

                partNodes.Add(names);
                partTriangles.Add(triangles);
                if (primitive.GetVertexAccessor("NORMAL") is not null)
                {
                    withNormals++;
                }
            }
        }

        MeshLevels levels = MeshLods.Plan(partNodes);
        int[] drawn = new int[levels.Count];
        for (int level = 0; level < levels.Count; level++)
        {
            foreach (int part in levels.PartsAt(level))
            {
                drawn[level] += partTriangles[part];
            }
        }

        return new ModelFacts
        {
            Parts = partTriangles.Count,
            PartsWithNormals = withNormals,
            Levels = drawn,
            Joints = ReadJoints(model),
            Takes = [.. model.LogicalAnimations.Select(ReadTake)],
            Materials = [.. model.LogicalMaterials.Select(ReadMaterial)],
        };
    }

    /// <summary>The name the content build gives a take: the animation's, or Take and its place in the file without one.</summary>
    private static string NameOf(Animation animation) => animation.Name ?? $"Take {animation.LogicalIndex}";

    private static ModelTake ReadTake(Animation animation)
    {
        string name = NameOf(animation);
        return new ModelTake(name, animation.Duration);
    }

    /// <summary>
    /// The node's name and those of the nodes it hangs under, innermost first, each node's <c>fv_part</c> property standing for its
    /// name, as the build names a part.
    /// </summary>
    private static List<string> GetNames(Node node)
    {
        List<string> names = [];
        for (Node? current = node; current is not null; current = current.VisualParent)
        {
            string name = ReadPart(current.Extras) ?? current.Name ?? string.Empty;
            names.Add(name);
        }

        return names;
    }

    private static string? ReadPart(JsonNode? extras)
    {
        if (extras is JsonObject values && values[PartProperty] is JsonValue value && value.TryGetValue(out string? text))
        {
            return text;
        }

        return null;
    }

    /// <summary>The first skin's joints, each after the joints it hangs under, without their namespace.</summary>
    private static List<string> ReadJoints(ModelRoot model)
    {
        if (model.LogicalSkins.Count == 0)
        {
            return [];
        }

        Skin skin = model.LogicalSkins[0];
        HashSet<Node> joints = [];
        for (int joint = 0; joint < skin.JointsCount; joint++)
        {
            joints.Add(skin.Joints[joint]);
        }

        List<(int Depth, int Joint)> placed = [];
        for (int joint = 0; joint < skin.JointsCount; joint++)
        {
            int depth = 0;
            for (Node? above = skin.Joints[joint].VisualParent; above is not null; above = above.VisualParent)
            {
                if (joints.Contains(above))
                {
                    depth++;
                }
            }

            placed.Add((depth, joint));
        }

        placed.Sort();
        List<string> names = [];
        foreach ((_, int joint) in placed)
        {
            string name = skin.Joints[joint].Name ?? $"joint{joint}";
            int colon = name.LastIndexOf(':');
            names.Add(name[(colon + 1)..]);
        }

        return names;
    }

    private static ModelMaterial ReadMaterial(Material material)
    {
        string name = material.Name ?? $"Material {material.LogicalIndex}";
        Image? image = material.FindChannel("BaseColor")?.Texture?.PrimaryImage;
        if (image is null || image.Content.IsEmpty)
        {
            return new ModelMaterial(name, 0, 0);
        }

        using Stream stream = image.Content.Open();
        ImageInfo? info = ImageInfo.FromStream(stream);
        if (info is not { } size)
        {
            return new ModelMaterial(name, 0, 0);
        }

        return new ModelMaterial(name, size.Width, size.Height);
    }
}
