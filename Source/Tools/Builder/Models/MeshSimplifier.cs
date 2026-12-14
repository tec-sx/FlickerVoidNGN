using FlickerVoid.EngineLegacy.Rendering.Meshes;

namespace FlickerVoid.Tools.Builder.Models;

/// <summary>
/// Makes a coarser level of detail of a part with meshoptimizer's simplifier: it keeps a share of the triangles, weighing the
/// normals and texture coordinates so seams and creases hold, keeps the part's open edges, and keeps only the vertices still used
/// with their own skin weights, blends and morphs, so the level skins fewer vertices too. Its node is named for the level
/// (<c>Body_LOD1</c>), which <see cref="MeshLods"/> draws in the part's place from that level on.
/// </summary>
public static class MeshSimplifier
{
    private const int AttributeCount = 5;
    private const float NormalWeight = 0.5f;
    private const float UvWeight = 1;
    private const float LargestError = 0.05f;

    private static readonly float[] Weights = [NormalWeight, NormalWeight, NormalWeight, UvWeight, UvWeight];

    public static MeshPart Simplify(MeshPart part, float keep, int level)
    {
        MeshOptimizerNative.Register();
        int vertexCount = part.Vertices.Length;
        float[] positions = new float[vertexCount * 3];
        float[] attributes = new float[vertexCount * AttributeCount];
        for (int vertex = 0; vertex < vertexCount; vertex++)
        {
            MeshVertex source = part.Vertices[vertex];
            positions[vertex * 3] = source.Position.X;
            positions[(vertex * 3) + 1] = source.Position.Y;
            positions[(vertex * 3) + 2] = source.Position.Z;
            int at = vertex * AttributeCount;
            attributes[at] = source.Normal.X;
            attributes[at + 1] = source.Normal.Y;
            attributes[at + 2] = source.Normal.Z;
            attributes[at + 3] = source.Uv.X;
            attributes[at + 4] = source.Uv.Y;
        }

        int triangles = part.Indices.Length / 3;
        int kept = Math.Max(1, (int)(triangles * Math.Clamp(keep, 0, 1)));
        uint[] destination = new uint[part.Indices.Length];
        nuint count = MeshOptimizerNative.meshopt_simplifyWithAttributes(
            destination,
            part.Indices,
            (nuint)part.Indices.Length,
            positions,
            (nuint)vertexCount,
            3 * sizeof(float),
            attributes,
            AttributeCount * sizeof(float),
            Weights,
            AttributeCount,
            0,
            (nuint)(kept * 3),
            LargestError,
            MeshOptimizerNative.LockBorder,
            out _);
        uint[] indices = destination.AsSpan(0, (int)count).ToArray();
        return Compact(part, indices, level);
    }

    /// <summary>The part over only the vertices the indices use, in the order first used, each with its own skin, blend and morphs.</summary>
    private static MeshPart Compact(MeshPart part, uint[] indices, int level)
    {
        int[] remap = new int[part.Vertices.Length];
        Array.Fill(remap, -1);
        List<int> used = [];
        for (int index = 0; index < indices.Length; index++)
        {
            int vertex = (int)indices[index];
            if (remap[vertex] < 0)
            {
                remap[vertex] = used.Count;
                used.Add(vertex);
            }

            indices[index] = (uint)remap[vertex];
        }

        MeshVertex[] vertices = new MeshVertex[used.Count];
        for (int vertex = 0; vertex < used.Count; vertex++)
        {
            vertices[vertex] = part.Vertices[used[vertex]];
        }

        SkinData? skin = CompactSkin(part.Skin, used);
        MorphData? morphs = CompactMorphs(part.Morphs, used);
        List<string> nodes = [.. part.Nodes];
        string name = nodes.Count > 0 ? nodes[0] : "Part";
        string levelName = $"{name}_LOD{level}";
        if (nodes.Count > 0)
        {
            nodes[0] = levelName;
        }
        else
        {
            nodes.Add(levelName);
        }

        return part with { Vertices = vertices, Indices = indices, Skin = skin, Morphs = morphs, Nodes = nodes };
    }

    private static SkinData? CompactSkin(SkinData? skin, List<int> used)
    {
        if (skin is null)
        {
            return null;
        }

        int stride = skin.Stride;
        byte[] data = new byte[used.Count * stride];
        byte[]? blends = skin.Blends is null ? null : new byte[used.Count];
        for (int vertex = 0; vertex < used.Count; vertex++)
        {
            int source = used[vertex];
            ReadOnlySpan<byte> from = skin.Data.AsSpan(source * stride, stride);
            from.CopyTo(data.AsSpan(vertex * stride, stride));
            if (blends is not null)
            {
                blends[vertex] = skin.Blends![source];
            }
        }

        return skin with { Data = data, Blends = blends };
    }

    private static MorphData? CompactMorphs(MorphData? morphs, List<int> used)
    {
        if (morphs is null)
        {
            return null;
        }

        int[] starts = new int[used.Count + 1];
        List<MorphDelta> deltas = [];
        for (int vertex = 0; vertex < used.Count; vertex++)
        {
            starts[vertex] = deltas.Count;
            ReadOnlySpan<MorphDelta> run = morphs.GetRun(used[vertex]);
            foreach (MorphDelta delta in run)
            {
                deltas.Add(delta);
            }
        }

        starts[used.Count] = deltas.Count;
        return new MorphData(starts, [.. deltas]);
    }
}
