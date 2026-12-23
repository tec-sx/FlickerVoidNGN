using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Logging;
using Straylight.Extensions.Terrain.Ground;
using Straylight.Extensions.Terrain.Modifiers;
using Straylight.Framework;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Terrain;

/// <summary>
/// What others lay over the sculpted ground without touching it: a river's bed, a road, a yard, a cellar's hole. Each owner has at most
/// one path, one area and one hole, told anew whenever they change, and the ground is as it was once they are removed or their owner is
/// destroyed. They may be told before a ground is loaded. The main thread's.
/// </summary>
public sealed class TerrainModifiers
{
    public const int MostOwners = 4096;
    public const int MostPathPoints = 1024;
    public const int MostOutlinePoints = 256;

    private const int TypeCount = 3;

    private readonly Game _game;
    private readonly LogCategory _log;
    private readonly EntityMap _owners = new EntityMap();
    private readonly List<Modifier> _order = new List<Modifier>();

    // Where the ground waits to be made anew: the least x and z, the most x and z.
    private readonly List<Vector4> _changed = new List<Vector4>();

    // A row an owner; its modifiers one of each type.
    private Modifier?[] _modifiers = Array.Empty<Modifier?>();
    private string[] _layers = Array.Empty<string>();
    private bool _isUnsorted;
    private bool _isFullTold;

    internal TerrainModifiers(Game game)
    {
        _game = game;
        _log = game.Engine.Log.Category("Terrain");
    }

    /// <summary>
    /// A band along points, flat at each point's height within its half width, that eases back to the ground beside it over the bank.
    /// Between two points height and width go evenly from one to the other.
    /// </summary>
    public void SetPath(Entity owner, ReadOnlySpan<Vector3> points, ReadOnlySpan<float> halfWidths, float bank, TerrainModifierModeType mode)
    {
        if (halfWidths.Length != points.Length)
        {
            throw new ArgumentException("A path has a half width for each point.", nameof(halfWidths));
        }

        Modifier? path = Take(owner, ModifierType.Path, points.Length, 2, MostPathPoints);
        if (path is null)
        {
            return;
        }

        for (int i = 0; i < points.Length; i++)
        {
            path.Points[i] = new Vector4(points[i], halfWidths[i]);
        }

        Lay(path, bank, mode);
    }

    /// <summary>The ground inside an outline (x and z, either way round) at a height, easing back to the ground outside it over the bank.</summary>
    public void SetArea(Entity owner, ReadOnlySpan<Vector2> outline, float height, float bank, TerrainModifierModeType mode)
    {
        SetOutline(owner, ModifierType.Area, outline, height, bank, mode);
    }

    /// <summary>
    /// No ground inside an outline: nothing drawn, stood on or walked over. It cuts the cells that lie wholly inside, so it is never
    /// larger than the outline and up to a cell smaller.
    /// </summary>
    public void SetHole(Entity owner, ReadOnlySpan<Vector2> outline)
    {
        SetOutline(owner, ModifierType.Hole, outline, 0, 0, TerrainModifierModeType.Set);
    }

    /// <summary>
    /// The layer the owner's path and area paint where they are flat, fading out over the first quarter of their bank; empty for none. A
    /// ground without a layer of the name stays as it was painted.
    /// </summary>
    public void SetLayer(Entity owner, string layer)
    {
        int row = GetRow(owner);
        if (row < 0 || _layers[row] == layer)
        {
            return;
        }

        _layers[row] = layer;
        for (int type = 0; type < TypeCount; type++)
        {
            Modifier? modifier = _modifiers[(row * TypeCount) + type];
            if (modifier is not null)
            {
                modifier.Layer = layer;
                Tell(modifier);
            }
        }
    }

    /// <summary>Takes away everything the owner laid.</summary>
    public void Remove(Entity owner)
    {
        int row = _owners.GetRow(owner);
        if (row < 0)
        {
            return;
        }

        for (int type = 0; type < TypeCount; type++)
        {
            Clear(row, (ModifierType)type);
        }

        int movedRow;
        _owners.Remove(owner, out row, out movedRow);
        _layers[row] = _layers[movedRow];
        _layers[movedRow] = string.Empty;
        Span<Modifier?> moved = _modifiers.AsSpan(movedRow * TypeCount, TypeCount);
        Span<Modifier?> into = _modifiers.AsSpan(row * TypeCount, TypeCount);
        moved.CopyTo(into);
        moved.Clear();
    }

    public bool Has(Entity owner)
    {
        return _owners.Has(owner);
    }

    /// <summary>Whether some of what was told is not laid over the ground yet.</summary>
    internal bool IsWaiting
    {
        get
        {
            return _changed.Count > 0;
        }
    }

    /// <summary>All of them, each after what it is laid over, as <see cref="Refresh"/> left them.</summary>
    internal ReadOnlySpan<Modifier> Order
    {
        get
        {
            return CollectionsMarshal.AsSpan(_order);
        }
    }

    /// <summary>Drops the modifiers of destroyed owners, puts the rest in order and marks the ground's tiles under what changed.</summary>
    internal void Refresh(TerrainGrid? grid)
    {
        for (int row = _owners.Count - 1; row >= 0; row--)
        {
            Entity owner = _owners.GetEntity(row);
            if (!_game.Entities.IsAlive(owner))
            {
                Remove(owner);
            }
        }

        if (_isUnsorted)
        {
            _order.Sort();
            _isUnsorted = false;
        }

        for (int i = 0; i < _changed.Count && grid is not null; i++)
        {
            Vector4 box = _changed[i];
            SampleArea under = grid.FindSamples(new Vector2(box.X, box.Y), new Vector2(box.Z, box.W));
            if (!under.IsEmpty)
            {
                grid.Mark(under.FirstX, under.FirstZ, under.LastX, under.LastZ, TileFlags.Ground);
            }
        }

        _changed.Clear();
    }

    private void SetOutline(Entity owner, ModifierType type, ReadOnlySpan<Vector2> outline, float height, float bank, TerrainModifierModeType mode)
    {
        Modifier? area = Take(owner, type, outline.Length, 3, MostOutlinePoints);
        if (area is null)
        {
            return;
        }

        for (int i = 0; i < outline.Length; i++)
        {
            area.Points[i] = new Vector4(outline[i].X, height, outline[i].Y, 0);
        }

        Lay(area, bank, mode);
    }

    // The owner's modifier of a type to fill in, the ground under what it was marked; none, and told, for a count of points out of range.
    private Modifier? Take(Entity owner, ModifierType type, int points, int least, int most)
    {
        int row = GetRow(owner);
        if (row < 0)
        {
            return null;
        }

        if (points < least || points > most)
        {
            Clear(row, type);
            string count = points.ToString(CultureInfo.InvariantCulture);
            string range = least.ToString(CultureInfo.InvariantCulture) + " to " + most.ToString(CultureInfo.InvariantCulture);
            _log.Write(LogLevel.Warning, "What " + Describe(owner) + " lays over the ground has " + count + " points and not " + range + ", so it is left out.");
            return null;
        }

        int slot = (row * TypeCount) + (int)type;
        Modifier? modifier = _modifiers[slot];
        if (modifier is null)
        {
            ulong id = _game.Names.GetId(owner).Value;
            if (id == 0)
            {
                id = owner.Value;
            }

            modifier = new Modifier(owner, id, type, _layers[row]);
            _modifiers[slot] = modifier;
            _order.Add(modifier);
        }
        else
        {
            Tell(modifier);
        }

        if (modifier.Points.Length != points)
        {
            modifier.Points = new Vector4[points];
        }

        return modifier;
    }

    private void Lay(Modifier modifier, float bank, TerrainModifierModeType mode)
    {
        modifier.Bank = MathF.Max(bank, 0);
        modifier.Mode = mode;
        modifier.Measure();
        Tell(modifier);
        _isUnsorted = true;
    }

    private void Clear(int row, ModifierType type)
    {
        int slot = (row * TypeCount) + (int)type;
        Modifier? modifier = _modifiers[slot];
        if (modifier is not null)
        {
            Tell(modifier);
            _order.Remove(modifier);
            _modifiers[slot] = null;
        }
    }

    private void Tell(Modifier modifier)
    {
        Vector4 box = new Vector4(modifier.Min, modifier.Max.X, modifier.Max.Y);
        _changed.Add(box);
    }

    // The owner's row, a new one for a new owner; -1, and told once, when there are as many as there can be.
    private int GetRow(Entity owner)
    {
        int row = _owners.GetRow(owner);
        if (row >= 0)
        {
            return row;
        }

        if (_owners.Count == MostOwners)
        {
            if (!_isFullTold)
            {
                string most = MostOwners.ToString(CultureInfo.InvariantCulture);
                _log.Write(LogLevel.Warning, "The ground is shaped by " + most + " entities, the most there can be, so what " + Describe(owner) + " and any after it lay is left out.");
                _isFullTold = true;
            }

            return -1;
        }

        row = _owners.Add(owner);
        if (_layers.Length < _owners.Capacity)
        {
            Array.Resize(ref _layers, _owners.Capacity);
            Array.Resize(ref _modifiers, _owners.Capacity * TypeCount);
        }

        _layers[row] = string.Empty;
        return row;
    }

    private string Describe(Entity owner)
    {
        string name = _game.Names.GetName(owner);
        EntityId id = _game.Names.GetId(owner);
        return "'" + name + "' (" + id.ToString() + ")";
    }
}
