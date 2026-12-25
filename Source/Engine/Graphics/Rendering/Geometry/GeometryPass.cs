using System;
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
        ShaderBytecode swayShader = shaders.Load("Scene", "SwayVertexMain");
        ShaderBytecode pixelShader = shaders.Load("Scene", "GeometryMain");
        PixelFormat[] formats = GBuffer.Formats;
        DepthState depth = new DepthState(true, true);
        GraphicsPipelineDescription description = new GraphicsPipelineDescription(vertexShader, pixelShader, formats);
        description.DepthFormat = ScreenTargets.DepthFormat;
        description.Depth = depth;
        description.CullMode = CullMode.Back;
        description.Name = "Geometry";
        _pipeline = device.CreateGraphicsPipeline(description);
        _masters = new MasterPipelines(device, resources, materials, vertexShader, swayShader, formats, ScreenTargets.DepthFormat, depth, "Geometry");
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
        Sort(context);
        context.Runs.SendGroup(context, MaterialTable.NoMaster);
        for (int index = 0; index < _drawnMasterCount; index++)
        {
            int master = _drawnMasters[index];
            _masterSeen[master] = false;
            GpuPipeline pipeline = _masters.Get(master);
            commands.SetPipeline(pipeline);
            context.Runs.SendGroup(context, master);
        }

        commands.EndRendering();
    }

    public void Dispose()
    {
        _masters.Dispose();
        _pipeline.Dispose();
    }

    /// <summary>Sorts each draw into its material's master, or none, leaves out what the pass does not draw, and notes the masters there are.</summary>
    private void Sort(RenderContext context)
    {
        DrawList draws = context.Draws;
        MeshFlags[] meshFlags = context.Scene.Meshes.Flags;
        int[] groups = draws.Group;
        _drawnMasterCount = 0;
        for (int draw = 0; draw < draws.Count; draw++)
        {
            bool single = draw < context.SkinDrawStart;
            groups[draw] = DrawList.Left;
            if (!draws.InView[draw] || (draws.MaterialFlags[draw] & MaterialFlags.Transparent) != 0 || (single && (meshFlags[draws.Row[draw]] & Unseen) != 0))
            {
                continue;
            }

            int master = draws.Master[draw];
            groups[draw] = master;
            context.Statistics.Drawn++;
            if (master != MaterialTable.NoMaster)
            {
                NoteMaster(master);
            }
        }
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
