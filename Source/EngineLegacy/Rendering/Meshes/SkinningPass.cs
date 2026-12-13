using System.Numerics;

using FlickerVoid.EngineLegacy.Graphics.Buffers;
using FlickerVoid.EngineLegacy.Graphics.Devices;
using FlickerVoid.EngineLegacy.Graphics.Pipelines;
using FlickerVoid.EngineLegacy.Rendering.Extraction;
using FlickerVoid.EngineLegacy.Rendering.Materials;
using FlickerVoid.EngineLegacy.Rendering.Outlines;
using FlickerVoid.EngineLegacy.Rendering.Pipeline;
using FlickerVoid.EngineLegacy.Rendering.Shadows;
using FlickerVoid.EngineLegacy.Runtime.Content;
using FlickerVoid.EngineLegacy.Runtime.Geometry;

namespace FlickerVoid.EngineLegacy.Rendering.Meshes;

/// <summary>
/// Turns the scene's meshes into draws, posing skinned ones as the frame's <see cref="SkinPalette"/> holds them and culling those
/// wholly outside the view (a posed one by the box the palette gives its skin, never without one), with where each mesh stood and
/// how it was posed in the frame before, then runs the skinning compute work that writes their posed vertex buffers. It uploads
/// the palette's joints once a frame (<see cref="JointBuffers"/>), which skinning reads and the vertex shaders of instanced skins
/// (<see cref="InstancedSkin"/>) read as they draw, their skinned parts gathered into one draw each (<see cref="SkinnedCopies"/>).
/// Each mesh draws the parts of the level of detail its size on screen picks (<see cref="MeshLods"/>), its vertices blending as
/// many joints as that level allows.
/// </summary>
internal sealed class SkinningPass : IRenderPass
{
    private readonly MeshLibrary _meshes;
    private readonly MeshSkinner _skinner;
    private readonly JointBuffers _joints;
    private readonly SkinnedCopies _copies;
    private readonly MaterialLibrary _materials;
    private readonly PreviousWorlds _previousWorlds = new();
    private readonly LevelChoices _levels = new();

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
        _levels.Begin();
        SkinPalette? skins = context.Skins;
        if (skins is not null)
        {
            _joints.Upload(skins);
            skins.MarkDrawn();
        }

        context.Joints = _joints.Current;
        context.PreviousJoints = _joints.Previous;
        Frustum view = new(context.View.ViewProjection);
        foreach (RenderMesh mesh in context.Scene.Meshes)
        {
            GpuModel model = _meshes.Get(mesh.Mesh, context.Meshes);
            Matrix4x4 previousWorld = _previousWorlds.Remember(mesh.Id, mesh.World);
            int level = ChooseLevel(context, mesh, model);
            int maxWeights = MeshLods.MaxWeights(level, context.MaxSkinWeights);
            bool instanced = (mesh.Flags & MeshFlags.InstancedSkin) != 0 && mesh.Method is null;
            if (skins is not null && model.IsSkinned && instanced && TryAddCopies(context, mesh, previousWorld, model, level, maxWeights, skins, view))
            {
                continue;
            }

            PosedVertices? posed = null;
            if (model.IsSkinned && skins is not null)
            {
                SkinLevel skinned = new(level, maxWeights, mesh.Method);
                posed = _skinner.Pose(mesh.Id, model, skins, _joints, skinned);
            }

            if (posed is { } drawnPosed)
            {
                CountPosed(context.Statistics, drawnPosed, level);
            }

            AddDraws(context, mesh, previousWorld, model, level, posed, view);
        }

        _copies.AddDraws(context);
    }

    public void Execute(RenderContext context)
    {
        _skinner.Dispatch(context.Commands, _joints.Current);
    }

    public void Dispose()
    {
        _skinner.Dispose();
        _joints.Dispose();
        _copies.Dispose();
    }

    private static void CountPosed(RenderStatistics statistics, PosedVertices posed, int level)
    {
        statistics.Posed++;
        statistics.CountPosedLevel(level);
        if (posed.Skinned)
        {
            statistics.Skinned++;
        }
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
    private bool TryAddCopies(RenderContext context, RenderMesh mesh, in Matrix4x4 previousWorld, GpuModel model, int level, int maxWeights, SkinPalette skins, in Frustum view)
    {
        if (_joints.Current is null || !skins.TryGet(mesh.Id, out SkinPose pose) || !MeshSkinner.Fits(pose, model))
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
        context.Statistics.CountPosedLevel(level);
        GpuSkinnedCopy copy = GpuSkinnedCopy.Create(mesh.World, previousWorld, now, before);
        bool boxed = skins.TryGetBounds(mesh.Id, out Bounds reach);
        foreach (int index in model.Levels.PartsAt(level))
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
            if (inView)
            {
                skins.MarkSeen(mesh.Id);
            }

            _copies.Add(part, material, outline, mesh.Flags, maxWeights, copy, bounds, inView);
        }

        return true;
    }

    private void AddDraws(RenderContext context, RenderMesh mesh, in Matrix4x4 previousWorld, GpuModel model, int level, PosedVertices? posed, in Frustum view)
    {
        foreach (int index in model.Levels.PartsAt(level))
        {
            AddDraw(context, mesh, previousWorld, model, index, posed, view);
        }
    }

    /// <summary>The level of detail the mesh draws at, by the size its model's box has on screen unless it forces one; 0 for a model of one level.</summary>
    private int ChooseLevel(RenderContext context, RenderMesh mesh, GpuModel model)
    {
        int count = model.Levels.Count;
        if (count == 1)
        {
            return 0;
        }

        if (mesh.Level >= 0)
        {
            return Math.Min(mesh.Level, count - 1);
        }

        Bounds placed = model.Bounds.Transform(mesh.World);
        float size = MeshLods.SizeOnScreen(placed, context.View);
        return _levels.Choose(mesh.Id, size, count);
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
        if (posed is null || part.Skin is null)
        {
            bounds = part.Bounds.Transform(mesh.World);
        }
        else if (context.Skins is { } skins && skins.TryGetBounds(mesh.Id, out Bounds reach))
        {
            bounds = reach.Transform(mesh.World);
        }

        // Only a gathering of copies draws as instanced skins; a rigid part of one, or one without a pose this frame, draws as any mesh does.
        MeshFlags flags = mesh.Flags & ~MeshFlags.InstancedSkin;
        bool inView = IsInView(context.Statistics, flags, bounds, view);
        if (inView && posed is not null)
        {
            context.Skins?.MarkSeen(mesh.Id);
        }

        context.Draws.Add(new MeshDraw(mesh.Id, mesh.World, previousWorld, part, vertices, previousVertices, material, outline, flags, bounds, inView) { Posed = posed is not null, Skinned = skinned });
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
