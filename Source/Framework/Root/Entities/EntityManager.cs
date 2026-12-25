using System;

namespace Straylight.Framework.Entities;

/// <summary>
/// Gives entities out and takes them back. A destroyed entity is dead at once; its rows stay in their tables until the frame's end,
/// when every table removes the <see cref="Destroyed"/> and <see cref="Sweep"/> sends their indices to wait. A freed index is given out
/// again only after <see cref="ReuseAfter"/> others were freed, so a kept entity of a past life is caught until its index came back
/// 255 times (Bitsquid's entity manager, Niklas Gray, 2014).
/// </summary>
public sealed class EntityManager
{
    /// <summary>How many freed indices wait before the oldest is given out again.</summary>
    public const int ReuseAfter = 1024;

    private const byte Inactive = 1;
    private const byte ListedAsChanged = 2;

    private byte[] _generations;
    private byte[] _flags;
    private int _nextIndex;
    private int _count;
    private int[] _free;
    private int _freeHead;
    private int _freeCount;
    private Entity[] _destroyed;
    private int _destroyedCount;
    private Entity[] _activeChanged;
    private int _activeChangedCount;

    public EntityManager()
        : this(1024)
    {
    }

    public EntityManager(int capacity)
    {
        int size = Math.Max(capacity, 1);
        _generations = new byte[size];
        _flags = new byte[size];
        _free = new int[ReuseAfter * 2];
        _destroyed = new Entity[64];
        _activeChanged = new Entity[64];
    }

    /// <summary>Live entities.</summary>
    public int Count
    {
        get
        {
            return _count;
        }
    }

    /// <summary>Destroyed since the last <see cref="Sweep"/>, each once, as they were when alive.</summary>
    public ReadOnlySpan<Entity> Destroyed
    {
        get
        {
            return new ReadOnlySpan<Entity>(_destroyed, 0, _destroyedCount);
        }
    }

    /// <summary>Live entities made active or inactive since the last <see cref="Sweep"/>, each once; read the state with <see cref="IsActive"/>.</summary>
    public ReadOnlySpan<Entity> ActiveChanged
    {
        get
        {
            return new ReadOnlySpan<Entity>(_activeChanged, 0, _activeChangedCount);
        }
    }

    public Entity Create()
    {
        int index;
        if (_freeCount > ReuseAfter || (_freeCount > 0 && _nextIndex > Entity.MaxIndex))
        {
            index = _free[_freeHead];
            _freeHead++;
            if (_freeHead == _free.Length)
            {
                _freeHead = 0;
            }

            _freeCount--;
        }
        else
        {
            if (_nextIndex > Entity.MaxIndex)
            {
                throw new InvalidOperationException("There can be at most 16,777,216 entities.");
            }

            index = _nextIndex;
            _nextIndex++;
            if (index == _generations.Length)
            {
                Grow();
            }

            _generations[index] = 1;
        }

        _flags[index] = 0;
        _count++;
        return new Entity(index, _generations[index]);
    }

    /// <summary>A batch, as a scene makes them.</summary>
    public void Create(Span<Entity> entities)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            entities[i] = Create();
        }
    }

    /// <summary>Dead from this call on; a dead or unknown entity is left as it is.</summary>
    public void Destroy(Entity entity)
    {
        if (!IsAlive(entity))
        {
            return;
        }

        int index = entity.Index;
        int generation = _generations[index] + 1;
        if (generation > byte.MaxValue)
        {
            generation = 1;
        }

        _generations[index] = (byte)generation;
        _count--;
        if (_destroyedCount == _destroyed.Length)
        {
            Array.Resize(ref _destroyed, _destroyed.Length * 2);
        }

        _destroyed[_destroyedCount] = entity;
        _destroyedCount++;
    }

    public bool IsAlive(Entity entity)
    {
        int index = entity.Index;
        return index < _nextIndex && _generations[index] == entity.Generation;
    }

    /// <summary>
    /// An inactive entity is not animated, drawn or heard; its body, its area and its place in the paths stay, and saves don't keep it.
    /// What leaves the world is destroyed. Entities start active.
    /// </summary>
    public void SetActive(Entity entity, bool active)
    {
        if (!IsAlive(entity))
        {
            return;
        }

        int index = entity.Index;
        byte flags = _flags[index];
        bool isActive = (flags & Inactive) == 0;
        if (isActive == active)
        {
            return;
        }

        if (active)
        {
            flags = (byte)(flags & ~Inactive);
        }
        else
        {
            flags = (byte)(flags | Inactive);
        }

        if ((flags & ListedAsChanged) == 0)
        {
            flags = (byte)(flags | ListedAsChanged);
            if (_activeChangedCount == _activeChanged.Length)
            {
                Array.Resize(ref _activeChanged, _activeChanged.Length * 2);
            }

            _activeChanged[_activeChangedCount] = entity;
            _activeChangedCount++;
        }

        _flags[index] = flags;
    }

    public bool IsActive(Entity entity)
    {
        return IsAlive(entity) && (_flags[entity.Index] & Inactive) == 0;
    }

    /// <summary>At the frame's end, once every table removed the <see cref="Destroyed"/>: their indices wait to be given out again.</summary>
    public void Sweep()
    {
        for (int i = 0; i < _destroyedCount; i++)
        {
            Free(_destroyed[i].Index);
        }

        for (int i = 0; i < _activeChangedCount; i++)
        {
            int index = _activeChanged[i].Index;
            _flags[index] = (byte)(_flags[index] & ~ListedAsChanged);
        }

        _destroyedCount = 0;
        _activeChangedCount = 0;
    }

    private void Free(int index)
    {
        if (_freeCount == _free.Length)
        {
            int[] larger = new int[_free.Length * 2];
            for (int i = 0; i < _freeCount; i++)
            {
                int from = _freeHead + i;
                if (from >= _free.Length)
                {
                    from -= _free.Length;
                }

                larger[i] = _free[from];
            }

            _free = larger;
            _freeHead = 0;
        }

        int tail = _freeHead + _freeCount;
        if (tail >= _free.Length)
        {
            tail -= _free.Length;
        }

        _free[tail] = index;
        _freeCount++;
    }

    private void Grow()
    {
        int size = Math.Min(_generations.Length * 2, Entity.MaxIndex + 1);
        Array.Resize(ref _generations, size);
        Array.Resize(ref _flags, size);
    }
}
