using FlickerVoid.EngineLegacy.Graphics.Buffers;
using FlickerVoid.EngineLegacy.Graphics.Commands;
using FlickerVoid.EngineLegacy.Graphics.Devices;
using FlickerVoid.EngineLegacy.Graphics.Textures;

namespace FlickerVoid.EngineLegacy.Hosting;

/// <summary>
/// Copies frames the GPU draws back to the CPU without waiting for it: a copy recorded into the command list of a frame in flight is
/// read once that list comes round again, when its <see cref="ICommandList.Begin"/> has waited for the GPU, and handed over as a
/// <see cref="ScenePicture"/>.
/// </summary>
public sealed class FrameReadback : IDisposable
{
    private readonly IGraphicsDevice _device;
    private readonly PendingCopy?[] _copies;

    public FrameReadback(IGraphicsDevice device, int framesInFlight)
    {
        _device = device;
        _copies = new PendingCopy?[framesInFlight];
    }

    /// <summary>
    /// Records a copy of the frame, a texture in the RenderTarget state with <see cref="TextureUsage.CopySource"/>, into the command
    /// list of the frame in flight at <paramref name="slot"/>, and leaves the frame in the RenderTarget state to be drawn over;
    /// <paramref name="taken"/> gets it when the slot is <see cref="Finish"/>ed.
    /// </summary>
    public void Copy(ICommandList commands, ITexture frame, int slot, Action<ScenePicture> taken)
    {
        if (_copies[slot] is not null)
        {
            throw new InvalidOperationException($"The frame in flight at {slot} still holds a copy; finish it as its command list begins.");
        }

        TextureDescription description = frame.Description;
        int pitch = description.Format.GetCopyRowPitch(description.Width);
        BufferDescription bufferDescription = new((long)pitch * description.Height, BufferUsage.CopyDestination, MemoryLocation.Readback) { Name = "Frame picture" };
        IBuffer buffer = _device.CreateBuffer(bufferDescription);
        commands.Barrier(frame, ResourceState.CopySource);
        commands.CopyTextureToBuffer(frame, buffer, 0);
        commands.Barrier(frame, ResourceState.RenderTarget);
        _copies[slot] = new PendingCopy(buffer, description.Width, description.Height, pitch, description.Format, taken);
    }

    /// <summary>Hands over the copy recorded at the slot, if any; call it once the slot's command list has begun again.</summary>
    public void Finish(int slot)
    {
        if (_copies[slot] is not { } copy)
        {
            return;
        }

        _copies[slot] = null;
        byte[] pixels = new byte[copy.Pitch * copy.Height];
        copy.Buffer.Read(pixels);
        copy.Buffer.Dispose();
        ScenePicture picture = new(copy.Width, copy.Height, copy.Pitch, copy.Format, pixels);
        copy.Taken(picture);
    }

    /// <summary>Hands over every copy left; call it once the device is idle.</summary>
    public void FinishAll()
    {
        for (int slot = 0; slot < _copies.Length; slot++)
        {
            Finish(slot);
        }
    }

    /// <summary>Lets go of the copies not handed over.</summary>
    public void Dispose()
    {
        for (int slot = 0; slot < _copies.Length; slot++)
        {
            _copies[slot]?.Buffer.Dispose();
            _copies[slot] = null;
        }
    }

    private sealed record PendingCopy(IBuffer Buffer, int Width, int Height, int Pitch, PixelFormat Format, Action<ScenePicture> Taken);
}
