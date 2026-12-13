using System.Numerics;

using FlickerVoid.EngineLegacy.Graphics.Commands;
using FlickerVoid.EngineLegacy.Graphics.Devices;
using FlickerVoid.EngineLegacy.Graphics.Pipelines;
using FlickerVoid.EngineLegacy.Graphics.Textures;
using FlickerVoid.EngineLegacy.Rendering.Pipeline;
using FlickerVoid.EngineLegacy.Rendering.PostProcessing;

namespace FlickerVoid.EngineLegacy.Rendering.Lighting;

/// <summary>
/// Shows the sun's beams while the mood's <see cref="LightingMood.BeamIntensity"/> is above 0, before the depth fade and the
/// haze (LightBeams.hlsl): each pixel's view ray is walked through the air round the focus (else the camera), up to
/// <see cref="LightingMood.BeamHeight"/> above it, and gathers light wherever the sun's shadow map says the sun reaches, so
/// whatever casts a shadow cuts shafts out of the lit air. The walk is done at half size and laid on the lit scene by depth. Its
/// pipelines and texture exist only while it draws.
/// </summary>
internal sealed class LightBeamPass : IRenderPass
{
    private const int GroupSize = 8;

    private readonly IGraphicsDevice _device;
    private readonly ShaderLibrary _shaders;
    private IPipeline? _march;
    private IPipeline? _blend;
    private ITexture? _shafts;

    public LightBeamPass(IGraphicsDevice device, ShaderLibrary shaders)
    {
        _device = device;
        _shaders = shaders;
    }

    /// <summary>Whether the frame draws beams: the mood asks for them.</summary>
    public static bool HasBeams(RenderContext context)
    {
        return context.Mood.BeamIntensity > 0;
    }

    public void Prepare(RenderContext context)
    {
        if (!HasBeams(context))
        {
            Release();
            return;
        }

        if (_march is null)
        {
            ComputePipelineDescription march = new() { ComputeShader = _shaders.Load("LightBeams", "MarchMain"), Name = "Light beam march" };
            _march = _device.CreateComputePipeline(march);
            ComputePipelineDescription blend = new() { ComputeShader = _shaders.Load("LightBeams", "BlendMain"), Name = "Light beam blend" };
            _blend = _device.CreateComputePipeline(blend);
        }

        ScreenTargets targets = context.Targets;
        int width = (targets.Width + 1) / 2;
        int height = (targets.Height + 1) / 2;
        if (_shafts is null || _shafts.Description.Width != width || _shafts.Description.Height != height)
        {
            _shafts?.Dispose();
            TextureDescription shafts = new(width, height, ScreenTargets.HdrFormat, TextureUsage.ShaderRead | TextureUsage.ShaderWrite) { Name = "Light beams" };
            _shafts = _device.CreateTexture(shafts);
        }
    }

    public void Execute(RenderContext context)
    {
        if (_march is null || _blend is null || _shafts is null)
        {
            return;
        }

        LightingMood mood = context.Mood;
        Matrix4x4.Invert(context.View.View, out Matrix4x4 cameraWorld);
        Vector3 center = context.Focus ?? cameraWorld.Translation;
        Vector3 color = mood.BeamColor * mood.BeamIntensity;
        float height = MathF.Max(mood.BeamHeight, 0.01f);
        ScreenTargets targets = context.Targets;
        LightBeamConstants constants = new(color, height, center.Y, context.FrameBuffer, _shafts.BindlessIndex, targets.Hdr.BindlessIndex);
        ICommandList commands = context.Commands;
        commands.Barrier(targets.Depth, ResourceState.ShaderRead);
        commands.Barrier(_shafts, ResourceState.ShaderWrite);
        commands.SetPipeline(_march);
        commands.PushConstants(constants);
        commands.Dispatch((_shafts.Description.Width + GroupSize - 1) / GroupSize, (_shafts.Description.Height + GroupSize - 1) / GroupSize);
        commands.Barrier(_shafts, ResourceState.ShaderRead);
        commands.Barrier(targets.Hdr, ResourceState.ShaderWrite);
        commands.SetPipeline(_blend);
        commands.PushConstants(constants);
        commands.Dispatch((targets.Width + GroupSize - 1) / GroupSize, (targets.Height + GroupSize - 1) / GroupSize);
        commands.Barrier(targets.Hdr, ResourceState.ShaderRead);
    }

    public void Dispose()
    {
        Release();
    }

    private void Release()
    {
        _march?.Dispose();
        _march = null;
        _blend?.Dispose();
        _blend = null;
        _shafts?.Dispose();
        _shafts = null;
    }
}
