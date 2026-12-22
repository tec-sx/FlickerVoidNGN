using System;
using System.Numerics;
using Straylight.Engine.Managers.Graphics.Rendering.Frame;
using Straylight.Engine.Managers.Graphics.Rendering.Skinning;

using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Materials;
using Straylight.Engine.Managers.Graphics.Pipelines;
using Straylight.Engine.Managers.Graphics.Scene;
using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Managers.Graphics.Rendering.Geometry;

/// <summary>
/// Draws glass over the lit scene, after the lighting and sky and before the depth fade: the lit scene is copied first
/// (<see cref="ScreenTargets.Behind"/>), for glass to bend and blur what is behind it, then the glass in view is drawn far to near
/// through its master's transparent shader, tested against the scene's depth and writing none. A pane in front of another sees the
/// scene behind both without the one behind it.
/// </summary>
internal sealed class TransparentPass : IDisposable
{
    private const MeshFlags Unseen = MeshFlags.ShadowOnly | MeshFlags.OutlineOnly;

    private readonly MasterPipelines _masters;
    private readonly ColorTarget[] _target = new ColorTarget[1];
    private float[] _order = new float[16];
    private int[] _glass = new int[16];
    private int _count;

    public TransparentPass(GraphicsDevice device, ShaderLibrary shaders, ResourceManager resources, MaterialTable materials)
    {
        ShaderBytecode vertexShader = shaders.Load("Scene", "VertexMain");
        PixelFormat[] formats = new PixelFormat[] { ScreenTargets.HdrFormat };
        DepthState depth = new DepthState(true, false);
        _masters = new MasterPipelines(device, resources, materials, vertexShader, formats, ScreenTargets.DepthFormat, depth, "Transparent");
    }

    /// <summary>The glass in view, farthest first; makes the copy of the scene behind it the first time there is any, before the frame is written.</summary>
    public void Prepare(RenderContext context)
    {
        _count = 0;
        DrawList draws = context.Draws;
        MeshFlags[] meshFlags = context.Scene.Meshes.Flags;
        Vector4 depthAxis = context.View.DepthAxis;
        for (int draw = 0; draw < draws.Count; draw++)
        {
            if (!draws.InView[draw] || (draws.MaterialFlags[draw] & MaterialFlags.Transparent) == 0)
            {
                continue;
            }

            // Batches' copies are never glass; instanced skins may be, drawn in view or not by their gathering.
            int row = draws.Row[draw];
            bool skinned = draw >= context.SkinDrawStart && draw < context.BatchDrawStart;
            if ((row < 0 && !skinned) || draws.Master[draw] == MaterialTable.NoMaster || draws.Indices[draw] == null)
            {
                continue;
            }

            if (row >= 0 && (meshFlags[row] & Unseen) != 0)
            {
                continue;
            }

            if (_count == _glass.Length)
            {
                Array.Resize(ref _glass, _count * 2);
                Array.Resize(ref _order, _count * 2);
            }

            Vector4 center = new Vector4(draws.Box[draw].Center, 1);
            float depth = Vector4.Dot(center, depthAxis);
            _order[_count] = -depth;
            _glass[_count] = draw;
            _count++;
        }

        if (_count == 0)
        {
            return;
        }

        Array.Sort(_order, _glass, 0, _count);
        context.Targets.EnsureBehind();
    }

    public void Execute(RenderContext context)
    {
        if (_count == 0)
        {
            return;
        }

        CommandList commands = context.Commands;
        ScreenTargets targets = context.Targets;
        GpuTexture behind = targets.Behind!;
        commands.Barrier(targets.Hdr, ResourceState.CopySource);
        commands.Barrier(behind, ResourceState.CopyDestination);
        commands.CopyTexture(targets.Hdr, behind);
        commands.Barrier(behind, ResourceState.ShaderRead);
        commands.Barrier(targets.Hdr, ResourceState.RenderTarget);

        // The attachment layout is the writable one, though the pipelines write no depth.
        commands.Barrier(targets.Depth, ResourceState.DepthWrite);
        _target[0] = new ColorTarget(targets.Hdr, LoadAction.Load);
        DepthTarget depth = new DepthTarget(targets.Depth, LoadAction.Load);
        commands.BeginRendering(_target, depth);
        Viewport viewport = new Viewport(0, 0, context.RenderWidth, context.RenderHeight);
        commands.SetViewport(viewport);
        commands.SetScissor(0, 0, context.RenderWidth, context.RenderHeight);
        DrawList draws = context.Draws;
        GpuPipeline? boundPipeline = null;
        GpuBuffer? boundIndices = null;
        for (int index = 0; index < _count; index++)
        {
            int draw = _glass[index];
            GpuPipeline pipeline = _masters.Get(draws.Master[draw]);
            if (!ReferenceEquals(pipeline, boundPipeline))
            {
                commands.SetPipeline(pipeline);
                boundPipeline = pipeline;
            }

            GpuBuffer indices = draws.Indices[draw]!;
            if (!ReferenceEquals(indices, boundIndices))
            {
                commands.SetIndexBuffer(indices, IndexFormat.UInt32);
                boundIndices = indices;
            }

            context.Statistics.Drawn++;
            SceneConstants constants = new SceneConstants(context.FrameBuffer, (uint)draw);
            int instances = 1;
            SkinnedCopyDraw skinned;
            if (context.TryGetSkinnedCopies(draw, out skinned))
            {
                constants.Copies = skinned.Copies.BindlessIndex;
                instances = skinned.InView;
            }

            commands.PushConstants(constants);
            commands.DrawIndexed(draws.IndexCount[draw], instances, draws.FirstIndex[draw]);
        }

        commands.EndRendering();
        commands.Barrier(targets.Hdr, ResourceState.ShaderRead);
        commands.Barrier(targets.Depth, ResourceState.ShaderRead);
    }

    public void Dispose()
    {
        _masters.Dispose();
    }
}
