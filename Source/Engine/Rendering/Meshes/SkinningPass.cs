using System.Numerics;

using FlickerVoid.Engine.Graphics.Buffers;
using FlickerVoid.Engine.Graphics.Devices;
using FlickerVoid.Engine.Graphics.Pipelines;
using FlickerVoid.Engine.Rendering.Extraction;
using FlickerVoid.Engine.Rendering.Materials;
using FlickerVoid.Engine.Rendering.Outlines;
using FlickerVoid.Engine.Rendering.Pipeline;
using FlickerVoid.Engine.Rendering.Shadows;
using FlickerVoid.Engine.Runtime.Content;
using FlickerVoid.Engine.Runtime.Geometry;

namespace FlickerVoid.Engine.Rendering.Meshes;

/// <summary>
/// Turns the scene's meshes into draws, posing skinned ones as the frame's <see cref="SkinPalette"/> holds them and culling those
/// wholly outside the view (a posed one by the box the palette gives its skin, never without one), with where each mesh stood and
/// how it was posed in the frame before, then runs the skinning compute work that writes their posed vertex buffers. It uploads
/// the palette's joints once a frame (<see cref="JointBuffers"/>), which skinning reads and the vertex shaders of instanced skins
/// (<see cref="InstancedSkin"/>) read as they draw, their skinned parts gathered into one draw each (<see cref="SkinnedCopies"/>).
/// </summary>
internal sealed class SkinningPass : IRenderPass
{
    private readonly MeshLibrary _meshes;
    private readonly MeshSkinner _skinner;
    private readonly JointBuffers _joints;
    private readonly SkinnedCopies _copies;
    private readonly MaterialLibrary _materials;
    private readonly PreviousWorlds _previousWorlds = new();

    public SkinningPass(IGraphicsDevice device, ShaderLibrary shaders, MeshLibrary meshes, MaterialLibrary materials)
    {
        _meshes = meshes;
        _skinner = new MeshSkinner(device, shaders);
        _joints = new JointBuffers(device);
        _copies = new SkinnedCopies(device);
        _materials = materials;
    }

    public void Prepare(RenderContext context)
    {
        _skinner.Begin();
        _copies.Begin();
        _previousWorlds.Begin();
        SkinPalette? skins = context.Skins;
        if (skins is not null)
        {
            _joints.Upload(skins);
        }

        context.Joints = _joints.Current;
        context.PreviousJoints = _joints.Previous;
        Frustum view = new(context.View.ViewProjection);
        foreach (RenderMesh mesh in context.Scene.Meshes)
        {
            GpuModel model = _meshes.Get(mesh.Mesh, context.Meshes);
            Matrix4x4 previousWorld = _previousWorlds.Remember(mesh.Id, mesh.World);
            if (skins is not null && model.IsSkinned && (mesh.Flags & MeshFlags.InstancedSkin) != 0 && TryAddCopies(context, mesh, previousWorld, model, skins, view))
            {
                continue;
            }

            PosedVertices? posed = null;
            if (model.IsSkinned && skins is not null)
            {
                posed = _skinner.Pose(mesh.Id, model, skins, _joints);
            }

            if (posed is { Skinned: true })
            {
                context.Statistics.Skinned++;
            }

            AddDraws(context, mesh, previousWorld, model, posed, view);
        }

        _copies.AddDraws(context);
    }

    public void Execute(RenderContext context)
    {
        _skinner.Dispatch(context.Commands, _joints.Current, context.MaxSkinWeights);
    }

    public void Dispose()
    {
        _skinner.Dispose();
        _joints.Dispose();
        _copies.Dispose();
    }

    /// <summary>Whether the view draws the part: neither shadow nor outline only, and not wholly outside it; counted when it is shown.</summary>
    private static bool IsInView(RenderStatistics statistics, MeshFlags flags, Bounds? bounds, in Frustum view)
    {
        if ((flags & (MeshFlags.ShadowOnly | MeshFlags.OutlineOnly)) != 0)
        {
            return false;
        }

        if (bounds is { } placed && !view.Intersects(placed))
        {
            statistics.Culled++;
            return false;
        }

        statistics.Drawn++;
        return true;
    }

    /// <summary>
    /// Gathers the skinned parts of an instanced skin into the frame's copies, each seen by the view or not by the box its skin
    /// stays in, and draws its rigid parts as any mesh's; false, drawing nothing, when the palette holds no pose for it or the
    /// frame has no joints.
    /// </summary>
    private bool TryAddCopies(RenderContext context, RenderMesh mesh, in Matrix4x4 previousWorld, GpuModel model, SkinPalette skins, in Frustum view)
    {
        if (_joints.Current is null || !skins.TryGet(mesh.Id, out SkinPose pose) || pose.JointCount < model.JointCount)
        {
            return false;
        }

        SkinOffsets now = _joints.Place(mesh.Id, pose);
        SkinOffsets? before = null;
        if (_joints.TryGetPrevious(mesh.Id, out SkinOffsets previous))
        {
            before = previous;
        }

        context.Statistics.InstancedSkins++;
        GpuSkinnedCopy copy = GpuSkinnedCopy.Create(mesh.World, previousWorld, now, before);
        bool boxed = skins.TryGetBounds(mesh.Id, out Bounds reach);
        for (int index = 0; index < model.Parts.Count; index++)
        {
            GpuMeshPart part = model.Parts[index];
            if (part.Skin is null)
            {
                AddDraw(context, mesh, previousWorld, model, index, null, view);
                continue;
            }

            Bounds bounds;
            if (boxed)
            {
                bounds = reach.Transform(mesh.World);
            }
            else
            {
                Bounds rest = part.Bounds.Transform(mesh.World);
                bounds = ShadowRenderer.PosedBounds(rest);
            }

            GpuMaterial material = FindMaterial(context, mesh, index);
            Outline? outline = FindOutline(mesh);
            bool inView = IsInView(context.Statistics, mesh.Flags, bounds, view);
            _copies.Add(part, material, outline, mesh.Flags, copy, bounds, inView);
        }

        return true;
    }

    private void AddDraws(RenderContext context, RenderMesh mesh, in Matrix4x4 previousWorld, GpuModel model, PosedVertices? posed, in Frustum view)
    {
        for (int index = 0; index < model.Parts.Count; index++)
        {
            AddDraw(context, mesh, previousWorld, model, index, posed, view);
        }
    }

    private void AddDraw(RenderContext context, RenderMesh mesh, in Matrix4x4 previousWorld, GpuModel model, int index, PosedVertices? posed, in Frustum view)
    {
        GpuMeshPart part = model.Parts[index];
        IBuffer vertices = part.Vertices;
        IBuffer previousVertices = part.Vertices;
        bool skinned = false;
        if (posed is { } pose)
        {
            vertices = pose.Current[index];
            previousVertices = pose.Previous[index];
            skinned = pose.Skinned && part.Skin is not null;
        }

        GpuMaterial material = FindMaterial(context, mesh, index);
        Outline? outline = FindOutline(mesh);
        Bounds? bounds = null;
        if (posed is null)
        {
            bounds = part.Bounds.Transform(mesh.World);
        }
        else if (context.Skins is { } skins && skins.TryGetBounds(mesh.Id, out Bounds reach))
        {
            bounds = reach.Transform(mesh.World);
        }

        bool inView = IsInView(context.Statistics, mesh.Flags, bounds, view);
        context.Draws.Add(new MeshDraw(mesh.Id, mesh.World, previousWorld, part, vertices, previousVertices, material, outline, mesh.Flags, bounds, inView) { Posed = posed is not null, Skinned = skinned });
    }

    private GpuMaterial FindMaterial(RenderContext context, RenderMesh mesh, int index)
    {
        string? materialPath = null;
        if (mesh.Materials is { } materials && index < materials.Length)
        {
            materialPath = materials[index];
        }

        return _materials.Get(materialPath, context.Textures);
    }

    // A shadow only mesh shows no outline.
    private static Outline? FindOutline(RenderMesh mesh)
    {
        if ((mesh.Flags & MeshFlags.ShadowOnly) != 0)
        {
            return null;
        }

        return mesh.Outline;
    }
}
