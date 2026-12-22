using System;
using System.Numerics;
using Straylight.Engine.Managers.Graphics.Scene;
using Straylight.Framework.Entities;
using Straylight.Framework.Presentation.Graphics.Views;

namespace Straylight.Framework.Presentation.Graphics.Lights;

/// <summary>
/// The lights entities carry, a point or a spot each, shining from where the entity stands (a spot along its -Z). A light that is
/// on is a row of its layer's render scene, kept in step as the look's rows are; one turned off, or whose entity is inactive,
/// leaves the scene and comes back as it was. Saves keep which lights were turned on or off and their colours. Pattern:
/// data-oriented table.
/// </summary>
public sealed class LightTable
{
    private readonly EntityMap _map = new EntityMap(64);
    private readonly TransformManager _transforms;
    private readonly EntityManager _entities;
    private readonly LayerScenes _scenes;
    private readonly RowOwners _pointOwners = new RowOwners();
    private readonly RowOwners _spotOwners = new RowOwners();
    private bool[] _isSpot;
    private PointLight[] _point;
    private SpotLight[] _spot;
    private byte[] _layer;
    private int[] _sceneRow;
    private bool[] _on;
    private bool[] _inactive;
    private bool[] _changed;
    private string[] _cookiePath;

    internal LightTable(TransformManager transforms, EntityManager entities, LayerScenes scenes)
    {
        _transforms = transforms;
        _entities = entities;
        _scenes = scenes;
        int capacity = _map.Capacity;
        _isSpot = new bool[capacity];
        _point = new PointLight[capacity];
        _spot = new SpotLight[capacity];
        _layer = new byte[capacity];
        _sceneRow = new int[capacity];
        _on = new bool[capacity];
        _inactive = new bool[capacity];
        _changed = new bool[capacity];
        _cookiePath = new string[capacity];
    }

    public int Count
    {
        get
        {
            return _map.Count;
        }
    }

    public ReadOnlySpan<Entity> Entities
    {
        get
        {
            return _map.Entities;
        }
    }

    /// <summary>A point light on an entity with a transform, in place of any light it had, on and on the world's layer.</summary>
    public void AddPoint(Entity entity, in PointLight light)
    {
        int row = Begin(entity);
        _isSpot[row] = false;
        _point[row] = light;
        AddSceneRow(row);
    }

    /// <summary>A spot light shining along the entity's -Z, in place of any light it had, on and on the world's layer.</summary>
    public void AddSpot(Entity entity, in SpotLight light)
    {
        int row = Begin(entity);
        _isSpot[row] = true;
        _spot[row] = light;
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
                OwnersOf(row).Set(_layer[row], _sceneRow[row], row);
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

    public bool IsSpot(Entity entity)
    {
        return _isSpot[RowOf(entity)];
    }

    /// <summary>The point light as it is now; a spot light's entity answers with an empty one.</summary>
    public PointLight GetPoint(Entity entity)
    {
        return _point[RowOf(entity)];
    }

    /// <summary>The spot light as it is now; a point light's entity answers with an empty one.</summary>
    public SpotLight GetSpot(Entity entity)
    {
        return _spot[RowOf(entity)];
    }

    public void SetColor(Entity entity, Vector3 color, float intensity)
    {
        int row = RowOf(entity);
        _changed[row] = true;
        int sceneRow = _sceneRow[row];
        if (_isSpot[row])
        {
            _spot[row].Color = color;
            _spot[row].Intensity = intensity;
            if (sceneRow >= 0)
            {
                SpotLights rows = SceneOf(row).SpotLights;
                rows.Color[sceneRow] = color;
                rows.Intensity[sceneRow] = intensity;
            }

            return;
        }

        _point[row].Color = color;
        _point[row].Intensity = intensity;
        if (sceneRow >= 0)
        {
            PointLights rows = SceneOf(row).PointLights;
            rows.Color[sceneRow] = color;
            rows.Intensity[sceneRow] = intensity;
        }
    }

    public bool IsOn(Entity entity)
    {
        return _on[RowOf(entity)];
    }

    /// <summary>Turns it on or off; an inactive entity's light stays out whatever this says.</summary>
    public void SetOn(Entity entity, bool on)
    {
        int row = RowOf(entity);
        _changed[row] = true;
        if (_on[row] == on)
        {
            return;
        }

        _on[row] = on;
        Relight(row);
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

    /// <summary>Its row among its layer's point or spot lights, or -1 while it is out or for an entity without a light.</summary>
    public int GetRow(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            return -1;
        }

        return _sceneRow[row];
    }

    /// <summary>The file its scene named the cookie by; empty for none.</summary>
    internal string GetCookiePath(Entity entity)
    {
        return _cookiePath[RowOf(entity)];
    }

    internal void SetCookiePath(Entity entity, string path)
    {
        _cookiePath[RowOf(entity)] = path;
    }

    internal bool WasChanged(Entity entity)
    {
        return _changed[RowOf(entity)];
    }

    /// <summary>What a scene file said is not a change a save keeps.</summary>
    internal void ClearChanged(Entity entity)
    {
        _changed[RowOf(entity)] = false;
    }

    internal void SetActive(Entity entity, bool active)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            return;
        }

        _inactive[row] = !active;
        Relight(row);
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

            Vector3 position = _transforms.GetWorldPosition(entity);
            int sceneRow = _sceneRow[row];
            if (_isSpot[row])
            {
                SpotLights spots = SceneOf(row).SpotLights;
                spots.X[sceneRow] = position.X;
                spots.Y[sceneRow] = position.Y;
                spots.Z[sceneRow] = position.Z;
                spots.Rotation[sceneRow] = _transforms.GetWorldRotation(entity);
            }
            else
            {
                PointLights points = SceneOf(row).PointLights;
                points.X[sceneRow] = position.X;
                points.Y[sceneRow] = position.Y;
                points.Z[sceneRow] = position.Z;
            }

            written++;
        }

        return written;
    }

    private int Begin(Entity entity)
    {
        if (!_transforms.Has(entity))
        {
            throw new ArgumentException("A light's entity has a transform.", nameof(entity));
        }

        Remove(entity);
        int row = _map.Add(entity);
        if (row == _isSpot.Length)
        {
            Grow(_map.Capacity);
        }

        _point[row] = new PointLight();
        _spot[row] = new SpotLight();
        _layer[row] = RenderLayers.World;
        _sceneRow[row] = -1;
        _on[row] = true;
        _inactive[row] = !_entities.IsActive(entity);
        _changed[row] = false;
        _cookiePath[row] = string.Empty;
        return row;
    }

    private void Relight(int row)
    {
        bool lit = _on[row] && !_inactive[row];
        bool inScene = _sceneRow[row] >= 0;
        if (lit && !inScene)
        {
            AddSceneRow(row);
        }
        else if (!lit && inScene)
        {
            RemoveSceneRow(row);
        }
    }

    private void AddSceneRow(int row)
    {
        if (!_on[row] || _inactive[row])
        {
            return;
        }

        Entity entity = _map.GetEntity(row);
        int layer = _layer[row];
        RenderScene scene = _scenes.Get(layer);
        Vector3 position = _transforms.GetWorldPosition(entity);
        int sceneRow;
        if (_isSpot[row])
        {
            Quaternion rotation = _transforms.GetWorldRotation(entity);
            sceneRow = scene.SpotLights.Add(position, rotation, in _spot[row]);
            _spotOwners.Set(layer, sceneRow, row);
        }
        else
        {
            sceneRow = scene.PointLights.Add(position, in _point[row]);
            _pointOwners.Set(layer, sceneRow, row);
        }

        _sceneRow[row] = sceneRow;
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
        int last;
        if (_isSpot[row])
        {
            SpotLights spots = scene.SpotLights;
            last = spots.Count - 1;
            if (sceneRow != last)
            {
                spots.X[sceneRow] = spots.X[last];
                spots.Y[sceneRow] = spots.Y[last];
                spots.Z[sceneRow] = spots.Z[last];
                spots.Range[sceneRow] = spots.Range[last];
                spots.Rotation[sceneRow] = spots.Rotation[last];
                spots.Color[sceneRow] = spots.Color[last];
                spots.Intensity[sceneRow] = spots.Intensity[last];
                spots.InnerConeAngle[sceneRow] = spots.InnerConeAngle[last];
                spots.OuterConeAngle[sceneRow] = spots.OuterConeAngle[last];
                spots.SourceRadius[sceneRow] = spots.SourceRadius[last];
                spots.CastsShadows[sceneRow] = spots.CastsShadows[last];
                spots.Cookie[sceneRow] = spots.Cookie[last];
            }

            spots.Count = last;
        }
        else
        {
            PointLights points = scene.PointLights;
            last = points.Count - 1;
            if (sceneRow != last)
            {
                points.X[sceneRow] = points.X[last];
                points.Y[sceneRow] = points.Y[last];
                points.Z[sceneRow] = points.Z[last];
                points.Range[sceneRow] = points.Range[last];
                points.Color[sceneRow] = points.Color[last];
                points.Intensity[sceneRow] = points.Intensity[last];
                points.SourceRadius[sceneRow] = points.SourceRadius[last];
                points.CastsShadows[sceneRow] = points.CastsShadows[last];
            }

            points.Count = last;
        }

        if (sceneRow != last)
        {
            RowOwners owners = OwnersOf(row);
            int owner = owners.Get(layer, last);
            owners.Set(layer, sceneRow, owner);
            _sceneRow[owner] = sceneRow;
        }

        _sceneRow[row] = -1;
    }

    private RowOwners OwnersOf(int row)
    {
        if (_isSpot[row])
        {
            return _spotOwners;
        }

        return _pointOwners;
    }

    private void MoveRow(int from, int to)
    {
        _isSpot[to] = _isSpot[from];
        _point[to] = _point[from];
        _spot[to] = _spot[from];
        _layer[to] = _layer[from];
        _sceneRow[to] = _sceneRow[from];
        _on[to] = _on[from];
        _inactive[to] = _inactive[from];
        _changed[to] = _changed[from];
        _cookiePath[to] = _cookiePath[from];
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
            throw new ArgumentException("The entity carries no light.", nameof(entity));
        }

        return row;
    }

    private void Grow(int capacity)
    {
        Array.Resize(ref _isSpot, capacity);
        Array.Resize(ref _point, capacity);
        Array.Resize(ref _spot, capacity);
        Array.Resize(ref _layer, capacity);
        Array.Resize(ref _sceneRow, capacity);
        Array.Resize(ref _on, capacity);
        Array.Resize(ref _inactive, capacity);
        Array.Resize(ref _changed, capacity);
        Array.Resize(ref _cookiePath, capacity);
    }
}
