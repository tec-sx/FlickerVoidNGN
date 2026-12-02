using System.Text.Json.Nodes;

using SharpGLTF.Schema2;

namespace FlickerVoid.Tools.Builder.Models;

/// <summary>
/// Names the morph targets of a model's skinned meshes: a mesh's <c>targetNames</c>, as Blender writes its shape keys', else the
/// mesh's name and the target's place (<c>Face.0</c>). Targets of the same name in different meshes are the same morph.
/// </summary>
internal static class GltfMorphs
{
    /// <summary>The property of a mesh's extras listing its targets' names in order.</summary>
    public const string TargetNamesProperty = "targetNames";

    /// <summary>The model's morphs: its skinned meshes' targets by name, in the order the nodes are met, each name once.</summary>
    public static List<string> Collect(ModelRoot model)
    {
        List<string> morphs = [];
        IEnumerable<Node> nodes = Node.Flatten(model.DefaultScene);
        foreach (Node node in nodes)
        {
            if (node.Mesh is null || node.Skin is null)
            {
                continue;
            }

            foreach (string name in Name(node.Mesh))
            {
                if (!morphs.Contains(name))
                {
                    morphs.Add(name);
                }
            }
        }

        return morphs;
    }

    /// <summary>The names of the mesh's targets, in order.</summary>
    public static string[] Name(Mesh mesh)
    {
        int count = 0;
        foreach (MeshPrimitive primitive in mesh.Primitives)
        {
            count = Math.Max(count, primitive.MorphTargetsCount);
        }

        JsonArray? written = null;
        if (mesh.Extras is JsonObject extras)
        {
            written = extras[TargetNamesProperty] as JsonArray;
        }

        string meshName = mesh.Name ?? $"Mesh{mesh.LogicalIndex}";
        string[] names = new string[count];
        for (int target = 0; target < count; target++)
        {
            string? name = null;
            if (written is not null && target < written.Count && written[target] is JsonValue value && value.TryGetValue(out string? text))
            {
                name = text;
            }

            names[target] = string.IsNullOrEmpty(name) ? $"{meshName}.{target}" : name;
        }

        return names;
    }
}
