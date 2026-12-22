using System;
using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Materials;
using Straylight.Engine.Managers.Graphics.Pipelines;
using Straylight.Engine.Managers.Graphics.Rendering.Frame;
using Straylight.Engine.Managers.Graphics.Rendering.Skinning;
using Straylight.Engine.Managers.Graphics.Scene;
using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Managers.Graphics.Rendering.Geometry;

/// <summary>
/// Draws the visible meshes' parts into the scene's depth and the <see cref="GBuffer"/>, unlit, for screen shadows and lighting to
/// read. Each draw reads its record in the frame buffer by its number. Materials with a master are drawn by the master's geometry
/// shader, a master at a time after those without; glass is left to the transparent pass, and meshes drawn only as shadows or
/// outlines are left out.
/// </summary>
internal sealed class GeometryPass : IDisposable
{
    private const MeshFlags Unseen = MeshFlags.ShadowOnly | MeshFlags.OutlineOnly;

    private readonly GpuPipeline _pipeline;
    private readonly MasterPipelines _masters;
    private readonly ColorTarget[] _targets;
    private int[] _drawnMasters = new int[8];
    private bool[] _masterSeen = new bool[8];
    private int _drawnMasterCount;

    public GeometryPass(GraphicsDevice device, ShaderLibrary shaders, ResourceManager resources, MaterialTable materials)
    {
        ShaderBytecode vertexShader = shaders.Load("Scene", "VertexMain");
        ShaderBytecode pixelShader = shaders.Load("Scene", "GeometryMain");
        PixelFormat[] formats = GBuffer.Formats;
        DepthState depth = new DepthState(true, true);
        GraphicsPipelineDescription description = new GraphicsPipelineDescription(vertexShader, pixelShader, formats);
        description.DepthFormat = ScreenTargets.DepthFormat;
        description.Depth = depth;
        description.CullMode = CullMode.Back;
        description.Name = "Geometry";
        _pipeline = device.CreateGraphicsPipeline(description);
        _masters = new MasterPipelines(device, resources, materials, vertexShader, formats, ScreenTargets.DepthFormat, depth, "Geometry");
        _targets = new ColorTarget[formats.Length];
    }

    public void Execute(RenderContext context)
    {
        CommandList commands = context.Commands;
        GpuTexture[] gBuffer = context.GBuffer.Targets;
        for (int index = 0; index < _targets.Length; index++)
        {
            GpuTexture target = gBuffer[index];
            commands.Barrier(target, ResourceState.RenderTarget);
            _targets[index] = new ColorTarget(target, LoadAction.Clear);
        }

        GpuTexture depthTarget = context.Depth;
        commands.Barrier(depthTarget, ResourceState.DepthWrite);
        DepthTarget clearDepth = new DepthTarget(depthTarget, LoadAction.Clear);
        commands.BeginRendering(_targets, clearDepth);
        Viewport viewport = new Viewport(0, 0, context.RenderWidth, context.RenderHeight);
        commands.SetViewport(viewport);
        commands.SetScissor(0, 0, context.RenderWidth, context.RenderHeight);
        commands.SetPipeline(_pipeline);
        _drawnMasterCount = 0;
        DrawParts(context, MaterialTable.NoMaster);
        for (int index = 0; index < _drawnMasterCount; index++)
        {
            int master = _drawnMasters[index];
            _masterSeen[master] = false;
            GpuPipeline pipeline = _masters.Get(master);
            commands.SetPipeline(pipeline);
            DrawParts(context, master);
        }

        commands.EndRendering();
    }

    public void Dispose()
    {
        _masters.Dispose();
        _pipeline.Dispose();
    }

    /// <summary>Draws the parts whose material has the master, or none; without one, notes the masters it passes over.</summary>
    private void DrawParts(RenderContext context, int master)
    {
        CommandList commands = context.Commands;
        DrawList draws = context.Draws;
        MeshFlags[] meshFlags = context.Scene.Meshes.Flags;
        SceneConstants constants = new SceneConstants(context.FrameBuffer);
        commands.PushConstants(constants);
        for (int draw = 0; draw < context.SkinDrawStart; draw++)
        {
            if ((meshFlags[draws.Row[draw]] & Unseen) == 0 && IsDrawn(draws, draw, master))
            {
                context.Statistics.Drawn++;
                context.Runs.Add(draws, draw);
            }
        }

        context.Runs.Send(commands);
        for (int draw = context.SkinDrawStart; draw < draws.Count; draw++)
        {
            if (!IsDrawn(draws, draw, master))
            {
                continue;
            }

            context.Statistics.Drawn++;
            constants.Draw = (uint)draw;
            commands.SetIndexBuffer(draws.Indices[draw]!, IndexFormat.UInt32);
            if (draw < context.BatchDrawStart)
            {
                // A part's instanced skins: the copies the camera sees, which lie first.
                SkinnedCopyDraw skinned = context.SkinnedCopies[draw - context.SkinDrawStart];
                constants.Copies = skinned.Copies.BindlessIndex;
                commands.PushConstants(constants);
                commands.DrawIndexed(draws.IndexCount[draw], skinned.InView, draws.FirstIndex[draw]);
                continue;
            }

            // The copies the view's cull kept, as many as it wrote into the part's arguments.
            BatchDraw batch = context.Batches[draws.Batch[draw]];
            constants.Copies = batch.Copies.BindlessIndex;
            constants.Visible = batch.Visible.BindlessIndex;
            commands.PushConstants(constants);
            long offset = BatchBuffers.ArgumentsOffset(draws.Part[draw]);
            commands.DrawIndexedIndirect(batch.Arguments, offset);
        }
    }

    private bool IsDrawn(DrawList draws, int draw, int master)
    {
        if (!draws.InView[draw] || (draws.MaterialFlags[draw] & MaterialFlags.Transparent) != 0)
        {
            return false;
        }

        int drawMaster = draws.Master[draw];
        if (drawMaster == master)
        {
            return true;
        }

        if (master == MaterialTable.NoMaster)
        {
            NoteMaster(drawMaster);
        }

        return false;
    }

    private void NoteMaster(int master)
    {
        if (master >= _masterSeen.Length)
        {
            int size = Math.Max(_masterSeen.Length * 2, master + 1);
            Array.Resize(ref _masterSeen, size);
        }

        if (_masterSeen[master])
        {
            return;
        }

        _masterSeen[master] = true;
        if (_drawnMasterCount == _drawnMasters.Length)
        {
            Array.Resize(ref _drawnMasters, _drawnMasters.Length * 2);
        }

        _drawnMasters[_drawnMasterCount] = master;
        _drawnMasterCount++;
    }
}
