using System;
using System.Collections.Generic;

using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Services.Common;

namespace Straylight.Engine.Managers.Graphics.Buffers;

/// <summary>
/// Room for many pieces of data of one use, such as the meshes' vertices and indices, in a few large buffers, so a piece costs no
/// buffer of its own and draws of different pieces need no other bound. A piece given back is taken again only once every command
/// list begun till then has run.
/// </summary>
internal sealed class BufferPool : IDisposable
{
    /// <summary>The size pages stop growing at; a larger piece has a page of its own size.</summary>
    public const long LargestPage = 64L << 20;

    private const long Alignment = 32;

    private readonly GraphicsDevice _device;
    private readonly BufferUsage _usage;
    private readonly string _name;
    private readonly List<Page> _pages = new List<Page>();
    private readonly Queue<Given> _given = new Queue<Given>();
    private long _nextPage;

    public BufferPool(GraphicsDevice device, BufferUsage usage, long firstPage, string name)
    {
        _device = device;
        _usage = usage;
        _nextPage = firstPage;
        _name = name;
    }

    /// <summary>The buffers the pieces lie in.</summary>
    public int PageCount => _pages.Count;

    public GpuBuffer GetPage(int page)
    {
        return _pages[page].Buffer;
    }

    public BufferRange Take(long size)
    {
        FreeGiven();
        long whole = RoundUp(size);
        BufferRange range = new BufferRange();
        range.Size = size;
        for (int index = 0; index < _pages.Count; index++)
        {
            if (_pages[index].Room.TryTake(whole, Alignment, out range.Start))
            {
                range.Buffer = _pages[index].Buffer;
                return range;
            }
        }

        long length = Math.Max(whole, _nextPage);
        BufferDescription description = new BufferDescription(length, _usage);
        description.Name = _name;
        GpuBuffer buffer = _device.CreateBuffer(description);
        Page page = new Page(buffer, new RangeAllocator(length));
        _pages.Add(page);
        _nextPage = Math.Min(_nextPage * 2, LargestPage);
        page.Room.TryTake(whole, Alignment, out range.Start);
        range.Buffer = buffer;
        return range;
    }

    /// <summary>Gives a piece back; one never taken is passed over.</summary>
    public void Give(in BufferRange range)
    {
        if (range.Buffer == null)
        {
            return;
        }

        _given.Enqueue(new Given(range, _device.Lists.Last));
    }

    public void Dispose()
    {
        for (int index = 0; index < _pages.Count; index++)
        {
            _pages[index].Buffer.Dispose();
        }

        _pages.Clear();
        _given.Clear();
    }

    private static long RoundUp(long size)
    {
        return (size + Alignment - 1) / Alignment * Alignment;
    }

    private void FreeGiven()
    {
        if (_given.Count == 0)
        {
            return;
        }

        ulong finished = _device.FinishedLists;
        while (_given.Count > 0 && _given.Peek().List <= finished)
        {
            Given given = _given.Dequeue();
            Free(given.Range);
        }
    }

    private void Free(in BufferRange range)
    {
        for (int index = 0; index < _pages.Count; index++)
        {
            Page page = _pages[index];
            if (!ReferenceEquals(page.Buffer, range.Buffer))
            {
                continue;
            }

            long whole = RoundUp(range.Size);
            page.Room.Give(range.Start, whole);
            if (page.Room.IsEmpty && _pages.Count > 1)
            {
                page.Buffer.Dispose();
                _pages.RemoveAt(index);
            }

            return;
        }
    }

    private readonly struct Page
    {
        public readonly GpuBuffer Buffer;
        public readonly RangeAllocator Room;

        public Page(GpuBuffer buffer, RangeAllocator room)
        {
            Buffer = buffer;
            Room = room;
        }
    }

    private readonly struct Given
    {
        public readonly BufferRange Range;
        public readonly ulong List;

        public Given(in BufferRange range, ulong list)
        {
            Range = range;
            List = list;
        }
    }
}
