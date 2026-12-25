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
/// shader, a master at a time after those without, and draws that have more to them than a flat painting (a relief with depth, a
/// decal on them) by the laid one, which costs more and is made when first needed; glass is left to the transparent pass, and meshes drawn only as
/// shadows or outlines are left out.
/// </summary>
internal sealed class GeometryPass : IDisposable
{
    private const MeshFlags Unseen = MeshFlags.ShadowOnly | MeshFlags.OutlineOnly;

    // The groups the pass sorts draws into: two for each master, and before them two for materials without one, the plain and the laid.
    private const int GroupsEach = 2;
    private const int Laid = 1;

    private readonly GraphicsDevice _device;
    private readonly ShaderLibrary _shaders;
    private readonly GpuPipeline _pipeline;
    private readonly MasterPipelines _masters;
    private readonly MasterPipelines _laidMasters;
    private readonly ColorTarget[] _targets;
    private GpuPipeline? _laidPipeline;
    private int[] _drawnGroups = new int[16];
    private bool[] _groupSeen = new bool[16];
    private int _drawnGroupCount;

    public GeometryPass(GraphicsDevice device, ShaderLibrary shaders, ResourceManager resources, MaterialTable materials)
    {
        _device = device;
        _shaders = shaders;
        _pipeline = CreatePipeline("Scene", "Geometry");
        ShaderBytecode vertexShader = shaders.Load("Scene", "VertexMain");
        ShaderBytecode swayShader = shaders.Load("Scene", "SwayVertexMain");
        PixelFormat[] formats = GBuffer.Formats;
        DepthState depth = new DepthState(true, true);
        _masters = new MasterPipelines(device, resources, materials, vertexShader, swayShader, formats, ScreenTargets.DepthFormat, depth, "Geometry", false);
        _laidMasters = new MasterPipelines(device, resources, materials, vertexShader, swayShader, formats, ScreenTargets.DepthFormat, depth, "Laid geometry", true);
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
        context.Runs.SendGroup(context, 0);
        for (int index = 0; index < _drawnGroupCount; index++)
        {
            int group = _drawnGroups[index];
            _groupSeen[group] = false;
            GpuPipeline pipeline = GetPipeline(group);
            commands.SetPipeline(pipeline);
            context.Runs.SendGroup(context, group);
        }

        commands.EndRendering();
    }

    public void Dispose()
    {
        _masters.Dispose();
        _laidMasters.Dispose();
        _pipeline.Dispose();
        if (_laidPipeline != null)
        {
            _laidPipeline.Dispose();
        }
    }

    private GpuPipeline GetPipeline(int group)
    {
        int master = (group / GroupsEach) - 1;
        bool laid = group % GroupsEach == Laid;
        if (master != MaterialTable.NoMaster)
        {
            MasterPipelines masters = laid ? _laidMasters : _masters;
            return masters.Get(master);
        }

        if (!laid)
        {
            return _pipeline;
        }

        if (_laidPipeline == null)
        {
            _laidPipeline = CreatePipeline("SceneLaid", "Laid geometry");
        }

        return _laidPipeline;
    }

    private GpuPipeline CreatePipeline(string shader, string name)
    {
        ShaderBytecode vertexShader = _shaders.Load("Scene", "VertexMain");
        ShaderBytecode pixelShader = _shaders.Load(shader, "GeometryMain");
        GraphicsPipelineDescription description = new GraphicsPipelineDescription(vertexShader, pixelShader, GBuffer.Formats);
        description.DepthFormat = ScreenTargets.DepthFormat;
        description.Depth = new DepthState(true, true);
        description.CullMode = CullMode.Back;
        description.Name = name;
        return _device.CreateGraphicsPipeline(description);
    }

    /// <summary>Sorts each draw into the group its pipeline draws, leaves out what the pass does not draw, and notes the groups there are.</summary>
    private void Sort(RenderContext context)
    {
        DrawList draws = context.Draws;
        MeshFlags[] meshFlags = context.Scene.Meshes.Flags;
        int[] groups = draws.Group;
        MaterialFlags laidBy = MaterialFlags.None;
        if (context.Parallax)
        {
            laidBy = MaterialFlags.Deep;
        }

        _drawnGroupCount = 0;
        for (int draw = 0; draw < draws.Count; draw++)
        {
            bool single = draw < context.SkinDrawStart;
            groups[draw] = DrawList.Left;
            MaterialFlags materialFlags = draws.MaterialFlags[draw];
            if (!draws.InView[draw] || (materialFlags & MaterialFlags.Transparent) != 0 || (single && (meshFlags[draws.Row[draw]] & Unseen) != 0))
            {
                continue;
            }

            int group = (draws.Master[draw] + 1) * GroupsEach;
            if (draws.Laid[draw] || (materialFlags & laidBy) != 0)
            {
                group += Laid;
                context.Statistics.LaidDraws++;
            }

            groups[draw] = group;
            context.Statistics.Drawn++;
            if (group != 0)
            {
                NoteGroup(group);
            }
        }
    }

    private void NoteGroup(int group)
    {
        if (group >= _groupSeen.Length)
        {
            int size = Math.Max(_groupSeen.Length * 2, group + 1);
            Array.Resize(ref _groupSeen, size);
        }

        if (_groupSeen[group])
        {
            return;
        }

        _groupSeen[group] = true;
        if (_drawnGroupCount == _drawnGroups.Length)
        {
            Array.Resize(ref _drawnGroups, _drawnGroups.Length * 2);
        }

        _drawnGroups[_drawnGroupCount] = group;
        _drawnGroupCount++;
    }
}
