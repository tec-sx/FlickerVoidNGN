using System;
using System.Numerics;
using Straylight.Engine.Managers.Graphics.Rendering.Frame;

using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Pipelines;
using Straylight.Engine.Managers.Graphics.Textures;

namespace Straylight.Engine.Managers.Graphics.Rendering.Lights;

/// <summary>
/// Shows the sun's beams while the mood's <see cref="LightingMood.BeamIntensity"/> is above 0, before the depth fade and the haze
/// (LightBeams.hlsl): each pixel's view ray is walked through the air round the focus (else the camera), up to
/// <see cref="LightingMood.BeamHeight"/> above it, and gathers light wherever the sun's shadow map says the sun reaches, so whatever
/// casts a shadow cuts shafts out of the lit air. The walk is done at half size and laid on the lit scene by depth. Its pipelines
/// and texture exist only while it draws.
/// </summary>
internal sealed class LightBeamPass : IDisposable
{
    private const int GroupSize = 8;

    private readonly GraphicsDevice _device;
    private readonly ShaderLibrary _shaders;
    private GpuPipeline? _march;
    private GpuPipeline? _blend;
    private GpuTexture? _shafts;

    public LightBeamPass(GraphicsDevice device, ShaderLibrary shaders)
    {
        _device = device;
        _shaders = shaders;
    }

    public void Prepare(RenderContext context)
    {
        if (context.Mood.BeamIntensity <= 0)
        {
            Release();
            return;
        }

        if (_march == null)
        {
            ShaderBytecode marchShader = _shaders.Load("LightBeams", "MarchMain");
            ComputePipelineDescription march = new ComputePipelineDescription(marchShader);
            march.Name = "Light beam march";
            _march = _device.CreateComputePipeline(march);
            ShaderBytecode blendShader = _shaders.Load("LightBeams", "BlendMain");
            ComputePipelineDescription blend = new ComputePipelineDescription(blendShader);
            blend.Name = "Light beam blend";
            _blend = _device.CreateComputePipeline(blend);
        }

        ScreenTargets targets = context.Targets;
        int width = (targets.Width + 1) / 2;
        int height = (targets.Height + 1) / 2;
        GpuTexture? shafts = _shafts;
        if (shafts != null && shafts.Description.Width == width && shafts.Description.Height == height)
        {
            return;
        }

        if (shafts != null)
        {
            shafts.Dispose();
        }

        TextureUsage usage = TextureUsage.ShaderRead | TextureUsage.ShaderWrite;
        TextureDescription description = new TextureDescription(width, height, ScreenTargets.HdrFormat, usage);
        description.Name = "Light beams";
        _shafts = _device.CreateTexture(description);
    }

    public void Execute(RenderContext context)
    {
        GpuPipeline? march = _march;
        GpuPipeline? blend = _blend;
        GpuTexture? shafts = _shafts;
        if (march == null || blend == null || shafts == null)
        {
            return;
        }

        LightingMood mood = context.Mood;
        Vector3 center = context.Camera.Position;
        if (context.HasFocus)
        {
            center = context.Focus;
        }

        ScreenTargets targets = context.Targets;
        LightBeamConstants constants = new LightBeamConstants();
        constants.Color = mood.BeamColor * mood.BeamIntensity;
        constants.Height = MathF.Max(mood.BeamHeight, 0.01f);
        constants.Base = center.Y;
        constants.Frame = context.FrameBuffer;
        constants.Shafts = shafts.BindlessIndex;
        constants.Output = targets.Hdr.BindlessIndex;
        CommandList commands = context.Commands;
        commands.Barrier(targets.Depth, ResourceState.ShaderRead);
        commands.Barrier(shafts, ResourceState.ShaderWrite);
        commands.SetPipeline(march);
        commands.PushConstants(constants);
        int shaftGroupsX = (shafts.Description.Width + GroupSize - 1) / GroupSize;
        int shaftGroupsY = (shafts.Description.Height + GroupSize - 1) / GroupSize;
        commands.Dispatch(shaftGroupsX, shaftGroupsY);
        commands.Barrier(shafts, ResourceState.ShaderRead);
        commands.Barrier(targets.Hdr, ResourceState.ShaderWrite);
        commands.SetPipeline(blend);
        commands.PushConstants(constants);
        int groupsX = (targets.Width + GroupSize - 1) / GroupSize;
        int groupsY = (targets.Height + GroupSize - 1) / GroupSize;
        commands.Dispatch(groupsX, groupsY);
        commands.Barrier(targets.Hdr, ResourceState.ShaderRead);
    }

    public void Dispose()
    {
        Release();
    }

    private void Release()
    {
        if (_march != null)
        {
            _march.Dispose();
            _blend!.Dispose();
        }

        if (_shafts != null)
        {
            _shafts.Dispose();
        }

        _march = null;
        _blend = null;
        _shafts = null;
    }
}
