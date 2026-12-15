using System;
using System.Numerics;
using Straylight.Engine.Managers.Graphics.Scene;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Presentation.Graphics;

/// <summary>
/// Boxes that change how what is in them is drawn, one an entity: fog (turned with its entity), indoors and baked light (unturned
/// boxes around it). Each is a row of its layer's render scene among those of its kind, kept in step as the looks' are; an inactive
/// entity's volume leaves the scene until it is active again. One indoor volume at a time is the cutaway, the storey opened to the
/// camera. Pattern: data-oriented table.
/// </summary>
public sealed class VolumeTable
{
    private const byte Fog = 0;
    private const byte Indoor = 1;
    private const byte Probes = 2;

    private readonly EntityMap _map = new EntityMap(64);
    private readonly TransformManager _transforms;
    private readonly EntityManager _entities;
    private readonly LayerScenes _scenes;
    private readonly RowOwners[] _owners = new RowOwners[] { new RowOwners(), new RowOwners(), new RowOwners() };
    private byte[] _kind;
    private FogVolume[] _fog;
    private IndoorDescription[] _indoor;
    private ProbeDescription[] _probes;
    private byte[] _layer;
    private int[] _sceneRow;
    private bool[] _inactive;
    private Entity _cutaway;

    internal VolumeTable(TransformManager transforms, EntityManager entities, LayerScenes scenes)
    {
        _transforms = transforms;
        _entities = entities;
        _scenes = scenes;
        int capacity = _map.Capacity;
        _kind = new byte[capacity];
        _fog = new FogVolume[capacity];
        _indoor = new IndoorDescription[capacity];
        _probes = new ProbeDescription[capacity];
        _layer = new byte[capacity];
        _sceneRow = new int[capacity];
        _inactive = new bool[capacity];
    }

    public int Count
    {
        get
        {
            return _map.Count;
        }
    }

    /// <summary>The indoor volume opened to the camera, or none.</summary>
    public Entity Cutaway
    {
        get
        {
            return _cutaway;
        }
    }

    public void AddFog(Entity entity, in FogVolume fog)
    {
        int row = Begin(entity, Fog);
        _fog[row] = fog;
        AddSceneRow(row);
    }

    public void AddIndoor(Entity entity, in IndoorDescription indoor)
    {
        int row = Begin(entity, Indoor);
        _indoor[row] = indoor;
        AddSceneRow(row);
    }

    public void AddProbes(Entity entity, in ProbeDescription probes)
    {
        int row = Begin(entity, Probes);
        _probes[row] = probes;
        AddSceneRow(row);
    }

    public bool Remove(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            return false;
        }

        RemoveSceneRow(row);
        int moved;
        _map.Remove(entity, out row, out moved);
        if (row != moved)
        {
            MoveRow(moved, row);
            if (_sceneRow[row] >= 0)
            {
                _owners[_kind[row]].Set(_layer[row], _sceneRow[row], row);
            }
        }

        _probes[moved].Baked = null;
        if (entity == _cutaway)
        {
            _cutaway = Entity.None;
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

    public bool IsFog(Entity entity)
    {
        return _kind[RowOf(entity)] == Fog;
    }

    public bool IsIndoor(Entity entity)
    {
        return _kind[RowOf(entity)] == Indoor;
    }

    /// <summary>0 for fog, 1 for indoors, 2 for probes.</summary>
    internal int GetKind(Entity entity)
    {
        return _kind[RowOf(entity)];
    }

    public FogVolume GetFog(Entity entity)
    {
        return _fog[RowOf(entity)];
    }

    public IndoorDescription GetIndoor(Entity entity)
    {
        return _indoor[RowOf(entity)];
    }

    public ProbeDescription GetProbes(Entity entity)
    {
        return _probes[RowOf(entity)];
    }

    /// <summary>The storey opened to the camera, an entity with an indoor volume; <see cref="Entity.None"/> closes it.</summary>
    public void SetCutaway(Entity indoor)
    {
        if (!indoor.IsNone && _kind[RowOf(indoor)] != Indoor)
        {
            throw new ArgumentException("The cutaway is an indoor volume.", nameof(indoor));
        }

        _cutaway = indoor;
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

    /// <summary>Its row among its layer's volumes of its kind, or -1 while its entity is inactive or for an entity without a volume.</summary>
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
        int written = 0;
        for (int i = 0; i < moved.Length; i++)
        {
            Entity entity = moved[i];
            int row = _map.GetRow(entity);
            if (row < 0 || _sceneRow[row] < 0 || !_transforms.Has(entity))
            {
                continue;
            }

            Write(row, entity, SceneOf(row), _sceneRow[row]);
            written++;
        }

        return written;
    }

    /// <summary>Every layer's cutaway: the row of the volume opened to the camera in its layer's scene, -1 in the others.</summary>
    internal void WriteCutaway()
    {
        int cutawayLayer = -1;
        int cutawayRow = -1;
        if (!_cutaway.IsNone)
        {
            int row = _map.GetRow(_cutaway);
            cutawayLayer = _layer[row];
            cutawayRow = _sceneRow[row];
        }

        for (int layer = 0; layer < RenderLayers.Count; layer++)
        {
            RenderScene? scene = _scenes.Find(layer);
            if (scene is null)
            {
                continue;
            }

            scene.Cutaway = -1;
            if (layer == cutawayLayer)
            {
                scene.Cutaway = cutawayRow;
            }
        }
    }

    private int Begin(Entity entity, byte kind)
    {
        if (!_transforms.Has(entity))
        {
            throw new ArgumentException("A volume's entity has a transform.", nameof(entity));
        }

        Remove(entity);
        int row = _map.Add(entity);
        if (row == _kind.Length)
        {
            Grow(_map.Capacity);
        }

        _kind[row] = kind;
        _layer[row] = RenderLayers.World;
        _sceneRow[row] = -1;
        _inactive[row] = !_entities.IsActive(entity);
        return row;
    }

    private void AddSceneRow(int row)
    {
        if (_inactive[row])
        {
            return;
        }

        Entity entity = _map.GetEntity(row);
        int layer = _layer[row];
        RenderScene scene = _scenes.Get(layer);
        int sceneRow;
        byte kind = _kind[row];
        if (kind == Fog)
        {
            sceneRow = scene.FogVolumes.Add(Vector3.Zero, Quaternion.Identity, in _fog[row]);
        }
        else if (kind == Indoor)
        {
            IndoorDescription indoor = _indoor[row];
            sceneRow = scene.Indoors.Add(Vector3.Zero, Vector3.Zero, indoor.Ambient, indoor.OutsideMuted);
        }
        else
        {
            ProbeDescription probes = _probes[row];
            sceneRow = scene.ProbeVolumes.Add((int)entity.Value, Vector3.Zero, probes.Size, probes.CountX, probes.CountY, probes.CountZ);
            scene.ProbeVolumes.Baked[sceneRow] = probes.Baked;
        }

        _sceneRow[row] = sceneRow;
        _owners[kind].Set(layer, sceneRow, row);
        Write(row, entity, scene, sceneRow);
    }

    private void Write(int row, Entity entity, RenderScene scene, int sceneRow)
    {
        Vector3 position = _transforms.GetWorldPosition(entity);
        byte kind = _kind[row];
        if (kind == Fog)
        {
            scene.FogVolumes.Position[sceneRow] = position;
            scene.FogVolumes.Rotation[sceneRow] = _transforms.GetWorldRotation(entity);
        }
        else if (kind == Indoor)
        {
            Vector3 half = _indoor[row].Size / 2;
            scene.Indoors.Min[sceneRow] = position - half;
            scene.Indoors.Max[sceneRow] = position + half;
        }
        else
        {
            scene.ProbeVolumes.Center[sceneRow] = position;
        }
    }

    private void RemoveSceneRow(int row)
    {
        int sceneRow = _sceneRow[row];
        if (sceneRow < 0)
        {
            return;
        }

        int layer = _layer[row];
        RenderScene scene = _scenes.Find(layer)!;
        byte kind = _kind[row];
        int last;
        if (kind == Fog)
        {
            FogVolumes fog = scene.FogVolumes;
            last = fog.Count - 1;
            fog.Position[sceneRow] = fog.Position[last];
            fog.Rotation[sceneRow] = fog.Rotation[last];
            fog.Volume[sceneRow] = fog.Volume[last];
            fog.Count = last;
        }
        else if (kind == Indoor)
        {
            IndoorVolumes indoors = scene.Indoors;
            last = indoors.Count - 1;
            indoors.Min[sceneRow] = indoors.Min[last];
            indoors.Max[sceneRow] = indoors.Max[last];
            indoors.Ambient[sceneRow] = indoors.Ambient[last];
            indoors.OutsideMuted[sceneRow] = indoors.OutsideMuted[last];
            indoors.Count = last;
        }
        else
        {
            ProbeVolumes probes = scene.ProbeVolumes;
            last = probes.Count - 1;
            probes.Id[sceneRow] = probes.Id[last];
            probes.Center[sceneRow] = probes.Center[last];
            probes.Size[sceneRow] = probes.Size[last];
            probes.CountX[sceneRow] = probes.CountX[last];
            probes.CountY[sceneRow] = probes.CountY[last];
            probes.CountZ[sceneRow] = probes.CountZ[last];
            probes.Baked[sceneRow] = probes.Baked[last];
            probes.Baked[last] = null;
            probes.Count = last;
        }

        if (sceneRow != last)
        {
            RowOwners owners = _owners[kind];
            int owner = owners.Get(layer, last);
            owners.Set(layer, sceneRow, owner);
            _sceneRow[owner] = sceneRow;
        }

        _sceneRow[row] = -1;
    }

    private void MoveRow(int from, int to)
    {
        _kind[to] = _kind[from];
        _fog[to] = _fog[from];
        _indoor[to] = _indoor[from];
        _probes[to] = _probes[from];
        _layer[to] = _layer[from];
        _sceneRow[to] = _sceneRow[from];
        _inactive[to] = _inactive[from];
    }

    private RenderScene SceneOf(int row)
    {
        return _scenes.Find(_layer[row])!;
    }

    private int RowOf(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            throw new ArgumentException("The entity marks no volume.", nameof(entity));
        }

        return row;
    }

    private void Grow(int capacity)
    {
        Array.Resize(ref _kind, capacity);
        Array.Resize(ref _fog, capacity);
        Array.Resize(ref _indoor, capacity);
        Array.Resize(ref _probes, capacity);
        Array.Resize(ref _layer, capacity);
        Array.Resize(ref _sceneRow, capacity);
        Array.Resize(ref _inactive, capacity);
    }
}
