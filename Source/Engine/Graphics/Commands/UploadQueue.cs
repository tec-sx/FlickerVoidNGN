using System;

using Straylight.Engine.Graphics.Buffers;
using Straylight.Engine.Graphics.Devices;

namespace Straylight.Engine.Graphics.Commands;

/// <summary>
/// Data on its way to GPU memory: copied into a mapped page and recorded in a command list of its own, which the device sends ahead
/// of the next list, so what is drawn with it finds it there and nobody waits. A load of more than <see cref="MostWaiting"/> sends
/// what it has as it goes. Three such lists take turns, each with a page it keeps; a load faster than the GPU waits for the oldest,
/// and the pages a full one needs beside its own are given back once the GPU has read them.
/// </summary>
internal sealed class UploadQueue : IDisposable
{
    /// <summary>The bytes copied before they are sent without waiting for a frame.</summary>
    public const long MostWaiting = 64L << 20;

    private const long PageSize = 4L << 20;
    private const int Turns = 3;

    // A copy into a texture starts on this, as every GPU takes it.
    private const long Alignment = 256;

    private readonly GraphicsDevice _device;
    private readonly CommandList[] _lists = new CommandList[Turns];
    private readonly GpuBuffer[] _ownPages = new GpuBuffer[Turns];
    private GpuBuffer _page;
    private long _offset;
    private long _waiting;
    private int _turn;
    private bool _open;

    public UploadQueue(GraphicsDevice device)
    {
        _device = device;
        for (int turn = 0; turn < Turns; turn++)
        {
            _lists[turn] = new CommandList(device);
            _ownPages[turn] = MakePage(PageSize);
        }

        _page = _ownPages[0];
    }

    /// <summary>Whether anything was recorded and not sent.</summary>
    public bool IsOpen => _open;

    /// <summary>The list to record copies in, begun when it is the first since the last was sent.</summary>
    public CommandList Open()
    {
        if (!_open)
        {
            _lists[_turn].Begin();
            _page = _ownPages[_turn];
            _offset = 0;
            _waiting = 0;
            _open = true;
        }

        return _lists[_turn];
    }

    /// <summary>Mapped room for data the open list then copies from; what waited is sent first when this is too much beside it.</summary>
    public GpuBuffer Take(long size, out long offset)
    {
        if (_open && _waiting + size > MostWaiting)
        {
            _device.FlushUploads();
            // The next list waits here until its last turn is read, whose pages are then given back before new ones are made.
            Open();
            _device.RunCompletedReleases();
        }

        Open();
        _waiting += size;
        if (_offset + size > _page.Description.Size)
        {
            LeavePage();
            long length = Math.Max(PageSize, size);
            _page = MakePage(length);
            _offset = 0;
        }

        offset = _offset;
        long end = _offset + size + Alignment - 1;
        _offset = end - (end % Alignment);
        return _page;
    }

    /// <summary>Ends the open list for the device to send, and moves on to the next one's turn.</summary>
    public CommandList Close()
    {
        CommandList list = _lists[_turn];
        list.End();
        LeavePage();
        _open = false;
        _turn = (_turn + 1) % Turns;
        return list;
    }

    public void Dispose()
    {
        LeavePage();
        for (int turn = 0; turn < Turns; turn++)
        {
            _lists[turn].Dispose();
            _ownPages[turn].Dispose();
        }
    }

    // A page beside the list's own is let go as the next is needed: the device keeps it until the GPU has read it.
    private void LeavePage()
    {
        if (!ReferenceEquals(_page, _ownPages[_turn]))
        {
            _page.Dispose();
            _page = _ownPages[_turn];
        }
    }

    private GpuBuffer MakePage(long size)
    {
        BufferDescription description = new BufferDescription(size, BufferUsage.CopySource, MemoryLocation.Upload);
        description.Name = "Uploads";
        return new GpuBuffer(_device, description, 0);
    }
}
