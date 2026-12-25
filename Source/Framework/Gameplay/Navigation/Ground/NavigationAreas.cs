using System;
using System.Collections.Generic;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Navigation.Ground;

/// <summary>
/// The kinds of ground beside the plain one (kind 0, cost 1), each a name and what a metre over it costs a way, and the covers that
/// make ground of a kind: one an owner, read by the tiles they lie over, which are built again when a cover comes, changes or goes.
/// </summary>
public sealed class NavigationAreas
{
    public const int MaxKinds = 8;

    /// <summary>A cover's height where it covers nothing.</summary>
    public const float NoCover = float.NegativeInfinity;

    /// <summary>The kind a cover gives ground that nobody walks on, as the bottom of a lift's shaft.</summary>
    public const byte NoGround = 255;

    private const float MostCost = 100;

    private readonly Tag[] _names = new Tag[MaxKinds];
    private readonly float[] _costs = new float[MaxKinds];
    private readonly List<GroundCover> _covers = new List<GroundCover>();
    private int _kindCount = 1;
    private Bounds[] _changes = new Bounds[8];
    private int _changeCount;

    internal NavigationAreas()
    {
        Array.Fill(_costs, 1);
    }

    /// <summary>The covers there are.</summary>
    public int Count
    {
        get
        {
            return _covers.Count;
        }
    }

    internal ReadOnlySpan<Bounds> Changes
    {
        get
        {
            return new ReadOnlySpan<Bounds>(_changes, 0, _changeCount);
        }
    }

    internal ReadOnlySpan<float> Costs
    {
        get
        {
            return _costs;
        }
    }

    /// <summary>The kind of the name with its cost, 1 to 100, made or given its new cost; 0 when seven others are there.</summary>
    public byte Register(Tag name, float cost)
    {
        byte kind;
        if (!TryFind(name, out kind))
        {
            if (_kindCount == MaxKinds)
            {
                return 0;
            }

            kind = (byte)_kindCount;
            _kindCount++;
            _names[kind] = name;
        }

        _costs[kind] = Math.Clamp(cost, 1, MostCost);
        return kind;
    }

    public bool TryFind(Tag name, out byte kind)
    {
        for (int i = 1; i < _kindCount; i++)
        {
            if (_names[i] == name)
            {
                kind = (byte)i;
                return true;
            }
        }

        kind = 0;
        return false;
    }

    public float GetCost(byte kind)
    {
        return _costs[kind];
    }

    /// <summary>Lays the owner's cover in place of its last one: a height for each square, row by row along x, or <see cref="NoCover"/>.</summary>
    public void Set(Entity owner, in NavigationCover cover, ReadOnlySpan<float> heights)
    {
        if (cover.Width <= 0 || cover.Depth <= 0 || !(cover.Cell > 0) || heights.Length != cover.Width * cover.Depth)
        {
            throw new ArgumentException("A cover has a height for each square of its grid.", nameof(heights));
        }

        Remove(owner);
        GroundCover laid = new GroundCover(owner, in cover, heights.ToArray());
        _covers.Add(laid);
        AddChange(in laid.Box);
    }

    public void Remove(Entity owner)
    {
        for (int i = 0; i < _covers.Count; i++)
        {
            if (_covers[i].Owner == owner)
            {
                AddChange(in _covers[i].Box);
                _covers.RemoveAt(i);
                return;
            }
        }
    }

    internal void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        if (_covers.Count == 0)
        {
            return;
        }

        for (int i = 0; i < destroyed.Length; i++)
        {
            Remove(destroyed[i]);
        }
    }

    // The covers over the area seen from above. What is given never changes, so a worker may read it.
    internal void Gather(float minX, float minZ, float maxX, float maxZ, List<GroundCover> into)
    {
        into.Clear();
        for (int i = 0; i < _covers.Count; i++)
        {
            GroundCover cover = _covers[i];
            if (cover.Box.Min.X <= maxX && cover.Box.Max.X >= minX && cover.Box.Min.Z <= maxZ && cover.Box.Max.Z >= minZ)
            {
                into.Add(cover);
            }
        }
    }

    internal void ClearChanges()
    {
        _changeCount = 0;
    }

    private void AddChange(in Bounds box)
    {
        if (_changeCount == _changes.Length)
        {
            Array.Resize(ref _changes, _changes.Length * 2);
        }

        _changes[_changeCount] = box;
        _changeCount++;
    }
}
