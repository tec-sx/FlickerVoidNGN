using System;
using System.Numerics;
using Straylight.Engine.Graphics.Buffers;
using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Pipelines;
using Straylight.Engine.Graphics.Rendering.Frame;
using Straylight.Engine.Graphics.Rendering.Skinning;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Graphics.Textures;
using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Graphics.Rendering.Geometry;

/// <summary>
/// Draws glass over the lit scene, after the lighting and sky and before the depth fade: the lit scene is copied first
/// (<see cref="ScreenTargets.Behind"/>), for glass to bend and blur what is behind it, then the glass in view is drawn far to near
/// through its master's transparent shader, the laid one where a decal lies on it, tested against the scene's depth and writing none. A pane in front of another sees the
/// scene behind both without the one behind it.
/// </summary>
internal sealed class TransparentPass : IDisposable
{
    private const MeshFlags Unseen = MeshFlags.ShadowOnly | MeshFlags.OutlineOnly;

    private readonly MasterPipelines _masters;
    private readonly MasterPipelines _laidMasters;
    private readonly ColorTarget[] _target = new ColorTarget[1];
    private float[] _order = new float[16];
    private int[] _glass = new int[16];
    private int _count;

    public TransparentPass(GraphicsDevice device, ShaderLibrary shaders, ResourceManager resources, MaterialTable materials)
    {
        ShaderBytecode vertexShader = shaders.Load("Scene", "VertexMain");
        PixelFormat[] formats = new PixelFormat[] { ScreenTargets.HdrFormat };
        DepthState depth = new DepthState(true, false);
        _masters = new MasterPipelines(device, resources, materials, vertexShader, vertexShader, formats, ScreenTargets.DepthFormat, depth, "Transparent", false);
        _laidMasters = new MasterPipelines(device, resources, materials, vertexShader, vertexShader, formats, ScreenTargets.DepthFormat, depth, "Laid transparent", true);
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
            if ((row < 0 && !skinned) || draws.Master[draw] == MaterialTable.NoMaster)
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
        DrawRuns runs = context.Runs;
        SceneConstants constants = new SceneConstants(context.FrameBuffer);
        commands.PushConstants(constants);
        GpuPipeline? boundPipeline = null;
        GpuBuffer? boundIndices = null;
        for (int index = 0; index < _count; index++)
        {
            // What lies farther is drawn before what lies nearer, so a run ends where the pipeline or the indices' buffer does.
            int draw = _glass[index];
            MasterPipelines masters = _masters;
            if (draws.Laid[draw])
            {
                masters = _laidMasters;
                context.Statistics.LaidDraws++;
            }

            GpuPipeline pipeline = masters.Get(draws.Master[draw]);
            bool skinned = draw >= context.SkinDrawStart;
            if (skinned || !ReferenceEquals(pipeline, boundPipeline) || !ReferenceEquals(draws.Indices[draw], boundIndices))
            {
                runs.Send(commands);
                boundIndices = draws.Indices[draw];
            }

            if (!ReferenceEquals(pipeline, boundPipeline))
            {
                commands.SetPipeline(pipeline);
                boundPipeline = pipeline;
            }

            context.Statistics.Drawn++;
            if (!skinned)
            {
                runs.Add(draws, draw);
                continue;
            }

            SkinnedCopyDraw copies = context.SkinnedCopies[draw - context.SkinDrawStart];
            SceneConstants copied = constants;
            copied.Draw = (uint)draw;
            copied.Copies = copies.Copies.BindlessIndex;
            commands.PushConstants(copied);
            commands.SetIndexBuffer(boundIndices!, IndexFormat.UInt32);
            commands.DrawIndexed(draws.IndexCount[draw], copies.InView, draws.FirstIndex[draw]);
            commands.PushConstants(constants);
        }

        runs.Send(commands);
        commands.EndRendering();
        commands.Barrier(targets.Hdr, ResourceState.ShaderRead);
        commands.Barrier(targets.Depth, ResourceState.ShaderRead);
    }

    public void Dispose()
    {
        _masters.Dispose();
        _laidMasters.Dispose();
    }
}
