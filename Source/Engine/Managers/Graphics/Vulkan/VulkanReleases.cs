using System;

namespace Straylight.Engine.Managers.Graphics.Vulkan;

/// <summary>What a <see cref="PendingRelease"/> destroys or frees.</summary>
internal enum ReleaseKind : byte
{
    Buffer,
    Image,
    ImageView,
    Memory,
    Sampler,
    Pipeline,
    CommandPool,
    QueryPool,
    AccelerationStructure,
    ResourceSlot,
    SamplerSlot,
    AccelerationStructureSlot,
    DlssFeature,
    RenderPass,
    Framebuffer,
    Semaphore,
}

/// <summary>A Vulkan object or a bindless slot to let go of once the GPU has passed a timeline value.</summary>
internal struct PendingRelease
{
    public ulong Value;
    public ulong Handle;
    public ReleaseKind Kind;
}

/// <summary>
/// Releases in the order they were asked for, which is the order of their timeline values: a ring of plain rows that grows by
/// doubling, so letting go of a GPU object makes no garbage.
/// </summary>
internal sealed class VulkanReleases
{
    private PendingRelease[] _items;
    private int _head;
    private int _count;

    /// <summary>Room for <paramref name="capacity"/> releases before the first growth; a power of two.</summary>
    public VulkanReleases(int capacity)
    {
        _items = new PendingRelease[capacity];
    }

    public int Count => _count;

    public void Add(ulong value, ReleaseKind kind, ulong handle)
    {
        if (_count == _items.Length)
        {
            Grow();
        }

        int tail = (_head + _count) & (_items.Length - 1);
        ref PendingRelease item = ref _items[tail];
        item.Value = value;
        item.Kind = kind;
        item.Handle = handle;
        _count++;
    }

    /// <summary>Takes the oldest release when the GPU has finished its timeline value.</summary>
    public bool TryTake(ulong completed, out PendingRelease release)
    {
        if (_count == 0 || _items[_head].Value > completed)
        {
            release = default;
            return false;
        }

        release = _items[_head];
        _head = (_head + 1) & (_items.Length - 1);
        _count--;
        return true;
    }

    private void Grow()
    {
        PendingRelease[] items = new PendingRelease[_items.Length * 2];
        int first = Math.Min(_count, _items.Length - _head);
        Array.Copy(_items, _head, items, 0, first);
        Array.Copy(_items, 0, items, first, _count - first);
        _items = items;
        _head = 0;
    }
}
