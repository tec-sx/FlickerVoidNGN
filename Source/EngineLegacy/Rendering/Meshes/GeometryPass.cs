using FlickerVoid.EngineLegacy.Graphics.Buffers;
using FlickerVoid.EngineLegacy.Graphics.Commands;
using FlickerVoid.EngineLegacy.Graphics.Devices;
using FlickerVoid.EngineLegacy.Graphics.Pipelines;
using FlickerVoid.EngineLegacy.Graphics.Textures;
using FlickerVoid.EngineLegacy.Rendering.Extraction;
using FlickerVoid.EngineLegacy.Rendering.Materials;
using FlickerVoid.EngineLegacy.Rendering.Pipeline;
using FlickerVoid.EngineLegacy.Runtime.Content;

namespace FlickerVoid.EngineLegacy.Rendering.Meshes;

/// <summary>
/// Draws the meshes the view sees into the scene's depth and the <see cref="GBuffer"/>, unlit, cutting away what the cutaway
/// does, for screen shadows and lighting to read. Each draw reads its record in the frame's data buffer by its number. Materials
/// with a master are drawn by its geometry pass, made the first time one is drawn and again when the content build changes it or
/// its file, both sides of the master's surfaces when it is two-sided, a master at a time after those without; glass is left to
/// the <see cref="TransparentPass"/>. A batch's part draws the copies its cull left in view, as many as its indirect arguments say,
/// and a part's instanced skins those the view sees, skinned as they are drawn.
/// </summary>
internal sealed class GeometryPass : IRenderPass
{
    private readonly IGraphicsDevice _device;
    private readonly ShaderBytecode _vertexShader;
    private readonly IPipeline _pipeline;
    private readonly MasterPipelines _masters;
    private readonly List<string> _drawnMasters = [];
    private readonly ColorTarget[] _targets = new ColorTarget[GBuffer.Formats.Count];

    public GeometryPass(IGraphicsDevice device, ShaderLibrary shaders, IContentManager content)
    {
        _device = device;
        _vertexShader = shaders.Load("Scene", "VertexMain");
        ShaderBytecode pixelShader = shaders.Load("Scene", "GeometryMain");
        _pipeline = CreatePipeline(pixelShader, CullMode.Back, "Geometry");
        _masters = new MasterPipelines(content, (shader, cull, master) => CreatePipeline(shader, cull, $"Geometry {master}"));
    }

    public void Prepare(RenderContext context)
    {
    }

    public void Execute(RenderContext context)
    {
        ICommandList commands = context.Commands;
        IReadOnlyList<ITexture> gBuffer = context.GBuffer.Targets;
        for (int index = 0; index < _targets.Length; index++)
        {
            ITexture target = gBuffer[index];
            commands.Barrier(target, ResourceState.RenderTarget);
            _targets[index] = new ColorTarget(target, LoadAction.Clear);
        }

        ITexture depthTarget = context.Targets.Depth;
        commands.Barrier(depthTarget, ResourceState.DepthWrite);
        DepthTarget clearDepth = new(depthTarget, LoadAction.Clear);
        commands.BeginRendering(_targets, clearDepth);
        commands.SetViewport(new Viewport(0, 0, context.RenderWidth, context.RenderHeight));
        commands.SetScissor(0, 0, context.RenderWidth, context.RenderHeight);
        commands.SetPipeline(_pipeline);
        _drawnMasters.Clear();
        DrawMeshes(context, null);
        foreach (string master in _drawnMasters)
        {
            IPipeline pipeline = _masters.Get(master);
            commands.SetPipeline(pipeline);
            DrawMeshes(context, master);
        }

        commands.EndRendering();
    }

    public void Dispose()
    {
        _pipeline.Dispose();
        _masters.Dispose();
    }

    private IPipeline CreatePipeline(ShaderBytecode pixelShader, CullMode cull, string name)
    {
        GraphicsPipelineDescription description = new()
        {
            VertexShader = _vertexShader,
            PixelShader = pixelShader,
            CullMode = cull,
            ColorFormats = GBuffer.Formats,
            DepthFormat = SceneRenderer.DepthFormat,
            Depth = new DepthState(Test: true, Write: true),
            Name = name,
        };
        return _device.CreateGraphicsPipeline(description);
    }

    /// <summary>Draws the meshes in view whose material has the master, or none; without one, notes the masters it passes over.</summary>
    private void DrawMeshes(RenderContext context, string? master)
    {
        ICommandList commands = context.Commands;
        for (int index = 0; index < context.Draws.Count; index++)
        {
            MeshDraw draw = context.Draws[index];
            if (!draw.InView || draw.Material.Transparent)
            {
                continue;
            }

            string? drawMaster = draw.Material.Master;
            if (!ContentManager.PathComparer.Equals(drawMaster, master))
            {
                if (master is null && !_drawnMasters.Contains(drawMaster!, ContentManager.PathComparer))
                {
                    _drawnMasters.Add(drawMaster!);
                }

                continue;
            }

            GpuMeshPart part = draw.Part;
            commands.SetIndexBuffer(part.Indices, IndexFormat.UInt32);
            if (draw.Instanced is { } instanced)
            {
                SceneConstants copies = new(context.FrameBuffer, (uint)index, instanced.Copies.BindlessIndex, instanced.Visible.BindlessIndex);
                commands.PushConstants(copies);
                commands.DrawIndexedIndirect(instanced.Arguments, instanced.ArgumentsOffset);
                continue;
            }

            if (draw.SkinnedCopies is { } skinnedCopies)
            {
                SceneConstants skins = new(context.FrameBuffer, (uint)index, skinnedCopies.Copies.BindlessIndex);
                commands.PushConstants(skins);
                commands.DrawIndexed(part.IndexCount, skinnedCopies.InView);
                continue;
            }

            SceneConstants constants = new(context.FrameBuffer, (uint)index);
            commands.PushConstants(constants);
            commands.DrawIndexed(part.IndexCount);
        }
    }
}
