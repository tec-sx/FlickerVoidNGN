using System;
using System.Numerics;

using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Cameras;
using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Scene;
using Straylight.Engine.Managers.Graphics.Textures;

namespace Straylight.Engine.Managers.Graphics.Rendering.Probes;

/// <summary>
/// Bakes an irradiance volume's probes with the rays live probes are traced with, but <see cref="ProbePass.BakeRays"/> of them a
/// probe: each bounce is a round of frames of its own renderer (one, or more for a volume of over
/// <see cref="ProbePass.MostTraced"/>), whose rays find the scene lit directly and by the probes of the bounce before. Needs a GPU
/// with ray queries.
/// </summary>
public sealed class IrradianceBaker : IDisposable
{
    // The frames' colour is never read; the rays write the probes.
    private const PixelFormat TargetFormat = PixelFormat.Rgba16Float;

    private readonly GraphicsDevice _device;
    private readonly GpuTexture _color;
    private readonly CommandList _commands;

    public IrradianceBaker(GraphicsManager graphics)
    {
        _device = graphics.Device;
        if ((_device.Features & GraphicsFeatures.RayQueries) == 0)
        {
            throw new NotSupportedException("Baking probes traces rays, and this GPU has no ray queries.");
        }

        Renderer = graphics.CreateRenderer(TargetFormat);
        Renderer.RayTracing = true;
        TextureDescription description = new TextureDescription(1, 1, TargetFormat, TextureUsage.RenderTarget);
        description.Name = "Probe bake";
        _color = _device.CreateTexture(description);
        _commands = _device.CreateCommandList();
    }

    /// <summary>The renderer whose frames trace the probes; give it the game's mood.</summary>
    public Renderer Renderer { get; }

    /// <summary>Bakes the probes of the scene's volume in that row; waits for the GPU after each frame.</summary>
    public IrradianceProbes Bake(RenderScene scene, int volume, int bounces)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(bounces, 1);
        ProbeVolumes volumes = scene.ProbeVolumes;
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(volume, volumes.Count);
        Vector3 center = volumes.Center[volume];
        ProbeGrid grid = new ProbeGrid(center, volumes.Size[volume], volumes.CountX[volume], volumes.CountY[volume], volumes.CountZ[volume]);
        IrradianceProbes probes = new IrradianceProbes(grid.CountX, grid.CountY, grid.CountZ);
        BufferDescription readbackDescription = new BufferDescription(probes.ByteCount, BufferUsage.CopyDestination, MemoryLocation.Readback);
        readbackDescription.Name = "Probe readback";
        using GpuBuffer readback = _device.CreateBuffer(readbackDescription);
        CameraProjection lens = CameraProjection.Perspective(90, 0.05f, 1000);
        CameraSetup camera = CameraSetup.FromPose(lens, center, Quaternion.Identity);
        ProbePass pass = Renderer.ProbePass;
        pass.StartBake(grid);
        try
        {
            int round = (grid.Count + ProbePass.MostTraced - 1) / ProbePass.MostTraced;
            int frames = bounces * round;
            for (int frame = 1; frame <= frames; frame++)
            {
                _commands.Begin();
                Renderer.Render(_commands, scene, _color, camera);
                if (frame == frames)
                {
                    pass.CopyProbes(_commands, readback);
                }

                _commands.End();
                _device.Submit(_commands);
                _device.WaitIdle();
            }
        }
        finally
        {
            pass.StopBake();
        }

        byte[] bytes = new byte[probes.ByteCount];
        readback.Read(bytes);
        probes.ReadFrom(bytes);
        return probes;
    }

    public void Dispose()
    {
        _device.WaitIdle();
        _commands.Dispose();
        _color.Dispose();
        Renderer.Dispose();
    }
}
