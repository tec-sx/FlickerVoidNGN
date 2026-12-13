using System;

namespace Straylight.Engine.Services.Memory;

/// <summary>Objects taken and given back instead of made anew; one thread uses a pool.</summary>
public sealed class Pool<T>
    where T : class
{
    private readonly Func<T> _create;
    private readonly Action<T>? _reset;
    private T[] _free;
    private int _freeCount;
    private int _created;

    /// <summary>Makes objects with <paramref name="create"/>; <paramref name="reset"/>, when given, clears one as it comes back.</summary>
    public Pool(Func<T> create, Action<T>? reset)
    {
        _create = create;
        _reset = reset;
        _free = new T[8];
    }

    /// <summary>Objects waiting to be rented.</summary>
    public int Free => _freeCount;

    /// <summary>Objects the pool has made.</summary>
    public int Created => _created;

    public T Rent()
    {
        if (_freeCount == 0)
        {
            _created++;
            return _create();
        }

        _freeCount--;
        T item = _free[_freeCount];
        _free[_freeCount] = null!;
        return item;
    }

    public void Return(T item)
    {
        if (_reset is not null)
        {
            _reset(item);
        }

        if (_freeCount == _free.Length)
        {
            Array.Resize(ref _free, _free.Length * 2);
        }

        _free[_freeCount] = item;
        _freeCount++;
    }
}
