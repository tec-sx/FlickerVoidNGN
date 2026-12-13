using System.Numerics;
using System.Runtime.InteropServices;

using FlickerVoid.EngineLegacy.Graphics.Buffers;
using FlickerVoid.EngineLegacy.Graphics.Devices;
using FlickerVoid.EngineLegacy.Graphics.Textures;
using FlickerVoid.EngineLegacy.Rendering.Materials;
using FlickerVoid.EngineLegacy.Runtime.Content;
using FlickerVoid.EngineLegacy.Runtime.Geometry;

namespace FlickerVoid.EngineLegacy.Rendering.Meshes;

/// <summary>
/// Makes each mesh the first time it is drawn, through the renderer's <see cref="MeshSources"/>, and keeps it on the GPU until the
/// file it was made from changes on disk and the next draw makes it again; a model the content build has not written yet has no
/// parts until it does.
/// </summary>
internal sealed class MeshLibrary : IDisposable
{
    private readonly IGraphicsDevice _device;
    private readonly IContentManager _content;
    private readonly Dictionary<string, Made> _models = new(ContentManager.PathComparer);
    private MeshSources? _sources;

    public MeshLibrary(IGraphicsDevice device, IContentManager content)
    {
        _device = device;
        _content = content;
        _content.Changed += HandleChanged;
    }

    /// <summary>The mesh as <paramref name="sources"/> make it; other sources than last time make every mesh again.</summary>
    public GpuModel Get(string mesh, MeshSources sources)
    {
        if (!ReferenceEquals(sources, _sources))
        {
            ReleaseAll();
            _sources = sources;
        }

        if (_models.TryGetValue(mesh, out Made? loaded))
        {
            return loaded.Model;
        }

        return Make(mesh, sources);
    }

    // Apart from Get, whose every call would otherwise allocate the upload lambda's closure.
    private GpuModel Make(string mesh, MeshSources sources)
    {
        MadeMesh? made = sources.Make(mesh, _content);
        if (made is null)
        {
            // Not built yet: nothing is drawn until the content build writes the model, which makes it then.
            string builtPath = Path.ChangeExtension(mesh, ".fvmodel");
            string fullPath = _content.GetFullPath(builtPath);
            GpuModel unbuilt = new([]);
            _models.Add(mesh, new Made(unbuilt, [fullPath]));
            return unbuilt;
        }

        List<string> files = [];
        if (made.File is not null)
        {
            string file = _content.GetFullPath(made.File);
            files.Add(file);
        }

        foreach (string other in made.OtherFiles)
        {
            string file = _content.GetFullPath(other);
            files.Add(file);
        }

        GpuMeshPart[] uploaded = [.. made.Model.Parts.Select(part => Upload(part, mesh))];
        IReadOnlyList<string>[] nodes = [.. made.Model.Parts.Select(static part => part.Nodes)];
        MeshLevels levels = MeshLods.Plan(nodes);
        GpuModel model = new(uploaded) { Levels = levels };
        _models.Add(mesh, new Made(model, files));
        return model;
    }

    public void Dispose()
    {
        _content.Changed -= HandleChanged;
        ReleaseAll();
    }

    private void ReleaseAll()
    {
        foreach (Made made in _models.Values)
        {
            Release(made.Model);
        }

        _models.Clear();
    }

    // The device releases the old buffers and textures once the GPU is done with them.
    private static void Release(GpuModel model)
    {
        foreach (GpuMeshPart part in model.Parts)
        {
            part.Dispose();
        }
    }

    private void HandleChanged(string fullPath)
    {
        List<string> changed = [];
        foreach ((string mesh, Made made) in _models)
        {
            if (made.Files.Contains(fullPath, ContentManager.PathComparer))
            {
                changed.Add(mesh);
            }
        }

        foreach (string mesh in changed)
        {
            if (_models.Remove(mesh, out Made? made))
            {
                Release(made.Model);
            }
        }
    }

    /// <summary>A mesh on the GPU and the full paths of the files it was made from, if any.</summary>
    private sealed record Made(GpuModel Model, IReadOnlyList<string> Files);

    private GpuMeshPart Upload(MeshPart part, string name)
    {
        byte[] vertexData = MemoryMarshal.AsBytes(part.Vertices.AsSpan()).ToArray();
        byte[] indexData = MemoryMarshal.AsBytes(part.Indices.AsSpan()).ToArray();
        BufferDescription vertexDescription = new(vertexData.Length, BufferUsage.ShaderRead | BufferUsage.AccelerationStructureInput) { Name = $"{name} vertices" };
        BufferDescription indexDescription = new(indexData.Length, BufferUsage.Index | BufferUsage.ShaderRead | BufferUsage.AccelerationStructureInput) { Name = $"{name} indices" };
        IBuffer vertices = _device.CreateBuffer(vertexDescription, vertexData);
        IBuffer indices = _device.CreateBuffer(indexDescription, indexData);

        GpuSkin? skin = null;
        if (part.Skin is { } skinData)
        {
            skin = UploadSkin(skinData, part.Morphs, name);
        }

        ITexture? texture = null;
        DdsImage? image = part.Material.BaseColorTexture;
        if (image is not null)
        {
            TextureDescription description = image.Describe(TextureUsage.ShaderRead) with { Name = $"{name} base color" };
            texture = _device.CreateTexture(description, image.Data);
        }

        Bounds bounds = Enclose(part);
        return new GpuMeshPart(vertices, part.Vertices.Length, indices, part.Indices.Length, skin, texture, part.Material.BaseColor, bounds);
    }

    /// <summary>The box around the part's vertices, each grown by as far as its morphs together can move it.</summary>
    private static Bounds Enclose(MeshPart part)
    {
        Bounds bounds = Bounds.Empty;
        for (int vertex = 0; vertex < part.Vertices.Length; vertex++)
        {
            Vector3 position = part.Vertices[vertex].Position;
            float reach = 0;
            if (part.Morphs is { } morphs)
            {
                foreach (MorphDelta delta in morphs.GetRun(vertex))
                {
                    reach += delta.Position.Length();
                }
            }

            Vector3 grown = new(reach);
            bounds = bounds.Include(position - grown);
            bounds = bounds.Include(position + grown);
        }

        return bounds;
    }

    /// <summary>
    /// The skin's bytes, then a mixed part's blend bytes from the next four-byte boundary, then the morphs' moves from the next
    /// (where their entries start, each vertex's first entry with one more after the last, then the entries), in one buffer.
    /// </summary>
    private GpuSkin UploadSkin(SkinData skin, MorphData? morphs, string name)
    {
        int blendsOffset = (skin.Data.Length + 3) / 4 * 4;
        int blendsLength = 0;
        if (skin.Blends is not null)
        {
            blendsLength = (skin.Blends.Length + 3) / 4 * 4;
        }

        int morphsOffset = blendsOffset + blendsLength;
        int startsBytes = 0;
        int morphsLength = 0;
        if (morphs is not null)
        {
            startsBytes = morphs.Starts.Length * sizeof(int);
            int deltaBytes = morphs.Deltas.Length * Marshal.SizeOf<MorphDelta>();
            morphsLength = sizeof(uint) + startsBytes + deltaBytes;
        }

        byte[] data = new byte[Math.Max(morphsOffset + morphsLength, 4)];
        skin.Data.CopyTo(data, 0);
        skin.Blends?.CopyTo(data, blendsOffset);
        uint morphsAt = JointBuffers.None;
        if (morphs is not null)
        {
            morphsAt = (uint)morphsOffset;
            int deltasOffset = morphsOffset + sizeof(uint) + startsBytes;
            Span<byte> header = data.AsSpan(morphsOffset);
            BitConverter.TryWriteBytes(header, (uint)deltasOffset);
            ReadOnlySpan<byte> starts = MemoryMarshal.AsBytes(morphs.Starts.AsSpan());
            Span<byte> startsAt = data.AsSpan(morphsOffset + sizeof(uint));
            starts.CopyTo(startsAt);
            ReadOnlySpan<byte> deltas = MemoryMarshal.AsBytes(morphs.Deltas.AsSpan());
            Span<byte> deltasAt = data.AsSpan(deltasOffset);
            deltas.CopyTo(deltasAt);
        }

        BufferDescription description = new(data.Length, BufferUsage.ShaderRead) { Name = $"{name} skin" };
        IBuffer buffer = _device.CreateBuffer(description, data);
        int jointCount = skin.CountJoints();
        int morphCount = CountMorphs(morphs);
        return new GpuSkin(buffer, skin.Influences, skin.Method, (uint)blendsOffset, jointCount) { MorphsOffset = morphsAt, MorphCount = morphCount };
    }

    private static int CountMorphs(MorphData? morphs)
    {
        int count = 0;
        if (morphs is null)
        {
            return count;
        }

        foreach (MorphDelta delta in morphs.Deltas)
        {
            count = Math.Max(count, delta.Morph + 1);
        }

        return count;
    }
}
