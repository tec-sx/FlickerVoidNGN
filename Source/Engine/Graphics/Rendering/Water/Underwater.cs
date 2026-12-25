using System;
using System.Numerics;
using Straylight.Engine.Graphics.Cameras;
using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Pipelines;
using Straylight.Engine.Graphics.Rendering.Frame;
using Straylight.Engine.Graphics.Rendering.Lights;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Graphics.Textures;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Graphics.Rendering.Water;

/// <summary>
/// Lays the water over the picture of an eye that is in it, or half in it: first the surface over the eye is drawn from straight above
/// into a few texels, the same mesh the picture shows, then every pixel of the lens under it is shaded. Only a perspective lens has an
/// eye, so a view from above costs nothing.
/// </summary>
internal sealed class Underwater : IDisposable
{
    private const int NearSize = 32;
    private const int GroupSize = 8;

    private static readonly PixelFormat[] NearFormats = new PixelFormat[] { PixelFormat.Rgba16Float };

    private readonly GraphicsDevice _device;
    private readonly ShaderLibrary _shaders;
    private readonly ColorTarget[] _target = new ColorTarget[1];
    private Bounds _lens;
    private GpuPipeline? _nearPipeline;
    private GpuPipeline? _shadePipeline;
    private GpuTexture? _near;

    public Underwater(GraphicsDevice device, ShaderLibrary shaders)
    {
        _device = device;
        _shaders = shaders;
    }

    /// <summary>Finds whether the lens reaches into any water of the scene; run before the lights are gathered.</summary>
    public void FindEye(RenderContext context)
    {
        context.EyeInWater = false;
        WaterSurfaces waters = context.Scene.Waters;
        if (waters.Count == 0 || !context.DrawsWater || context.Camera.Projection.Kind != ProjectionKind.Perspective)
        {
            return;
        }

        Matrix4x4 toWorld;
        if (!Matrix4x4.Invert(context.View.ViewProjection, out toWorld))
        {
            return;
        }

        Vector3 eye = context.Camera.Position;
        _lens = new Bounds(eye, eye);
        for (int corner = 0; corner < 4; corner++)
        {
            float x = (corner & 1) == 0 ? -1 : 1;
            float y = corner < 2 ? -1 : 1;
            Vector4 clip = new Vector4(x, y, 0, 1);
            Vector4 place = Vector4.Transform(clip, toWorld);
            Vector3 point = new Vector3(place.X, place.Y, place.Z) / place.W;
            Vector3 least = Vector3.Min(_lens.Min, point);
            Vector3 most = Vector3.Max(_lens.Max, point);
            _lens = new Bounds(least, most);
        }

        for (int row = 0; row < waters.Count; row++)
        {
            if (waters.IsWhole(row) && IsOver(waters, row))
            {
                context.EyeInWater = true;
                return;
            }
        }
    }

    /// <summary>Whether the lens is under the highest the surface stands, and within its box.</summary>
    public bool IsOver(WaterSurfaces waters, int row)
    {
        Bounds box = waters.Box[row];
        if (_lens.Min.Y > box.Max.Y)
        {
            return false;
        }

        bool within = box.Min.X <= _lens.Max.X && box.Max.X >= _lens.Min.X && box.Min.Z <= _lens.Max.Z && box.Max.Z >= _lens.Min.Z;
        return within || waters.Type[row] == WaterSurfaceType.Following;
    }

    /// <summary>Writes what the shaders need of the lens into the frame's part of the water's buffer.</summary>
    public void Prepare(RenderContext context, ref GpuWaterFrame frame)
    {
        Ensure();
        frame.Near = GpuLight.None;
        if (!context.EyeInWater)
        {
            return;
        }

        // A little more than the lens, so that its rim is a texel in.
        Vector3 size = _lens.Max - _lens.Min;
        float wider = MathF.Max(size.X, size.Z);
        float span = MathF.Max(wider, 0.001f) * 1.2f;
        Vector3 middle = (_lens.Min + _lens.Max) / 2;
        frame.Near = _near!.BindlessIndex;
        frame.NearMin = new Vector2(middle.X - (span / 2), middle.Z - (span / 2));
        frame.NearSize = span;
        frame.NearLevel = middle.Y;
    }

    public void Execute(RenderContext context, WaterRows rows)
    {
        if (!context.EyeInWater)
        {
            return;
        }

        CommandList commands = context.Commands;
        ScreenTargets targets = context.Targets;
        GpuTexture near = _near!;
        WaterConstants constants = new WaterConstants();
        constants.Frame = context.FrameBuffer;
        commands.Barrier(near, ResourceState.RenderTarget);
        _target[0] = new ColorTarget(near, LoadAction.Clear, Vector4.Zero);
        commands.BeginRendering(_target);
        Viewport viewport = new Viewport(0, 0, NearSize, NearSize);
        commands.SetViewport(viewport);
        commands.SetScissor(0, 0, NearSize, NearSize);
        commands.SetPipeline(_nearPipeline!);
        for (int row = 0; row < rows.Count; row++)
        {
            if (rows.OverEye[row])
            {
                rows.Draw(commands, constants, row);
            }
        }

        commands.EndRendering();
        commands.Barrier(near, ResourceState.ShaderRead);
        commands.Barrier(targets.Depth, ResourceState.ShaderRead);
        commands.Barrier(targets.Hdr, ResourceState.ShaderWrite);
        commands.SetPipeline(_shadePipeline!);
        constants.Output = targets.Hdr.BindlessIndex;
        commands.PushConstants(constants);
        int groupsX = (targets.Width + GroupSize - 1) / GroupSize;
        int groupsY = (targets.Height + GroupSize - 1) / GroupSize;
        commands.Dispatch(groupsX, groupsY);
        commands.Barrier(targets.Hdr, ResourceState.ShaderRead);
    }

    public void Dispose()
    {
        if (_near == null)
        {
            return;
        }

        _nearPipeline!.Dispose();
        _shadePipeline!.Dispose();
        _near.Dispose();
        _near = null;
    }

    private void Ensure()
    {
        if (_near != null)
        {
            return;
        }

        ShaderBytecode nearVertex = _shaders.Load("Underwater", "NearVertex");
        ShaderBytecode nearPixel = _shaders.Load("Underwater", "NearPixel");
        GraphicsPipelineDescription above = new GraphicsPipelineDescription(nearVertex, nearPixel, NearFormats);
        above.CullMode = CullMode.None;
        above.Name = "Water over the eye";
        _nearPipeline = _device.CreateGraphicsPipeline(above);
        ShaderBytecode shadeShader = _shaders.Load("Underwater", "UnderMain");
        ComputePipelineDescription shade = new ComputePipelineDescription(shadeShader);
        shade.Name = "Under water";
        _shadePipeline = _device.CreateComputePipeline(shade);
        TextureUsage usage = TextureUsage.RenderTarget | TextureUsage.ShaderRead;
        TextureDescription near = new TextureDescription(NearSize, NearSize, NearFormats[0], usage);
        near.Name = "Water over the eye";
        _near = _device.CreateTexture(near);
    }
}
