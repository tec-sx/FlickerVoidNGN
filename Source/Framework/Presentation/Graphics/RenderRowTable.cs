using System;
using Straylight.Engine.Graphics.Scene;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Coats;
using Straylight.Framework.Graphics.Views;
using Straylight.Framework.Graphics.Volumes;

namespace Straylight.Framework.Graphics;

/// <summary>
/// What an entity adds to how things are drawn, one of a kind an entity: <see cref="FogTable"/>, <see cref="IndoorTable"/>,
/// <see cref="ProbeTable"/>, <see cref="DecalTable"/> and <see cref="CoatTable"/>, so one entity may have all of them. Each is a row of
/// its layer's render scene, kept in step as the looks' are; an inactive entity's leaves the scene until it is active again. Pattern:
/// data-oriented table.
/// </summary>
public abstract class RenderRowTable
{
    private protected readonly TransformManager Transforms;
    private protected readonly LayerScenes Scenes;
    private readonly EntityMap _map = new EntityMap(16);
    private readonly EntityManager _entities;
    private readonly RowOwners _owners = new RowOwners();
    private byte[] _layer;
    private int[] _sceneRow;
    private bool[] _inactive;

    private protected RenderRowTable(TransformManager transforms, EntityManager entities, LayerScenes scenes)
    {
        Transforms = transforms;
        Scenes = scenes;
        _entities = entities;
        _layer = new byte[_map.Capacity];
        _sceneRow = new int[_map.Capacity];
        _inactive = new bool[_map.Capacity];
    }

    public int Count
    {
        get
        {
            return _map.Count;
        }
    }

    /// <summary>Those with a row, in the order of the rows, until the next is added or removed.</summary>
    public ReadOnlySpan<Entity> Entities
    {
        get
        {
            return _map.Entities;
        }
    }

    private protected int Capacity
    {
        get
        {
            return _map.Capacity;
        }
    }

    public virtual bool Remove(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            return false;
        }

        RemoveSceneRow(row);
        int moved;
        _map.Remove(entity, out row, out moved);
        MoveRow(moved, row);
        if (row != moved)
        {
            _layer[row] = _layer[moved];
            _sceneRow[row] = _sceneRow[moved];
            _inactive[row] = _inactive[moved];
            if (_sceneRow[row] >= 0)
            {
                _owners.Set(_layer[row], _sceneRow[row], row);
            }
        }

        return true;
    }

    public void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = 0; i < destroyed.Length; i++)
        {
            Remove(destroyed[i]);
        }
    }

    public bool Has(Entity entity)
    {
        return _map.Has(entity);
    }

    public int GetLayer(Entity entity)
    {
        return _layer[RowOf(entity)];
    }

    public void SetLayer(Entity entity, int layer)
    {
        LayerScenes.Check(layer);
        int row = RowOf(entity);
        if (_layer[row] == layer)
        {
            return;
        }

        RemoveSceneRow(row);
        _layer[row] = (byte)layer;
        AddSceneRow(row);
    }

    /// <summary>Its row among its layer's of its kind, or -1 while its entity is inactive or for an entity without one.</summary>
    public int GetRow(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            return -1;
        }

        return _sceneRow[row];
    }

    internal void SetActive(Entity entity, bool active)
    {
        int row = _map.GetRow(entity);
        if (row < 0 || _inactive[row] == !active)
        {
            return;
        }

        _inactive[row] = !active;
        if (active)
        {
            AddSceneRow(row);
        }
        else
        {
            RemoveSceneRow(row);
        }
    }

    internal int WriteMoved(ReadOnlySpan<Entity> moved)
    {
        if (_map.Count == 0)
        {
            return 0;
        }

        int written = 0;
        for (int i = 0; i < moved.Length; i++)
        {
            Entity entity = moved[i];
            int row = _map.GetRow(entity);
            if (row < 0 || _sceneRow[row] < 0 || !Transforms.Has(entity))
            {
                continue;
            }

            Write(row, entity, Scenes.Find(_layer[row])!, _sceneRow[row]);
            written++;
        }

        return written;
    }

    /// <summary>The entity's row in place of the one it had, in the world's layer, its values still to be set and <see cref="AddSceneRow"/> to be called.</summary>
    private protected int Begin(Entity entity)
    {
        if (!Transforms.Has(entity))
        {
            throw new ArgumentException("What is drawn at an entity needs a transform there.", nameof(entity));
        }

        Remove(entity);
        int row = _map.Add(entity);
        if (row == _layer.Length)
        {
            Array.Resize(ref _layer, _map.Capacity);
            Array.Resize(ref _sceneRow, _map.Capacity);
            Array.Resize(ref _inactive, _map.Capacity);
            Grow(_map.Capacity);
        }

        _layer[row] = RenderLayers.World;
        _sceneRow[row] = -1;
        _inactive[row] = !_entities.IsActive(entity);
        return row;
    }

    private protected void AddSceneRow(int row)
    {
        if (_inactive[row])
        {
            return;
        }

        Entity entity = _map.GetEntity(row);
        int layer = _layer[row];
        RenderScene scene = Scenes.Get(layer);
        int sceneRow = AddTo(scene, entity, row);
        _sceneRow[row] = sceneRow;
        _owners.Set(layer, sceneRow, row);
        Write(row, entity, scene, sceneRow);
    }

    private protected Entity EntityAt(int row)
    {
        return _map.GetEntity(row);
    }

    private protected int RowOf(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            throw new ArgumentException("The entity has none of this kind.", nameof(entity));
        }

        return row;
    }

    /// <summary>Adds the row's values to the render scene and answers their row there; where it stands is written after.</summary>
    private protected abstract int AddTo(RenderScene scene, Entity entity, int row);

    /// <summary>Writes where the entity stands.</summary>
    private protected abstract void Write(int row, Entity entity, RenderScene scene, int sceneRow);

    /// <summary>Takes a row out of the render scene, the last of its kind moved into its place, and answers which that was.</summary>
    private protected abstract int RemoveFrom(RenderScene scene, int sceneRow);

    /// <summary>Moves a row's values to the place of one removed (which may be itself) and lets go of what it held.</summary>
    private protected abstract void MoveRow(int from, int to);

    private protected abstract void Grow(int capacity);

    private void RemoveSceneRow(int row)
    {
        int sceneRow = _sceneRow[row];
        if (sceneRow < 0)
        {
            return;
        }

        int layer = _layer[row];
        int last = RemoveFrom(Scenes.Find(layer)!, sceneRow);
        if (sceneRow != last)
        {
            int owner = _owners.Get(layer, last);
            _owners.Set(layer, sceneRow, owner);
            _sceneRow[owner] = sceneRow;
        }

        _sceneRow[row] = -1;
    }
}
