using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Scenes;

/// <summary>A loaded scene: the entities it made, those spawned into it and the travellers that came to it.</summary>
public sealed class Scene
{
    public readonly string Path;

    /// <summary>Loaded apart from the game's scenes (a menu's stage): no travel, save or new game takes it, spawned copies never join it, and its ids are its own.</summary>
    public readonly bool IsApart;

    internal readonly List<EntityId> Destroyed = new List<EntityId>();
    internal readonly List<SpawnRecord> Spawned = new List<SpawnRecord>();
    internal readonly List<KeptRow> Kept = new List<KeptRow>();

    /// <summary>The game's names, or a scene apart's own: its ids never meet the world's.</summary>
    internal readonly EntityNames Names;

    private readonly EntityMap _map;
    private readonly List<string> _unknownKinds = new List<string>();
    private SceneOriginType[] _origins;
    private string?[] _templates;
    private bool _loaded = true;

    internal Scene(string path, EntityNames names, int capacity, bool apart)
    {
        Path = path;
        IsApart = apart;
        Names = names;
        _map = new EntityMap(Math.Max(capacity, 16));
        _origins = new SceneOriginType[_map.Capacity];
        _templates = new string?[_map.Capacity];
    }

    /// <summary>Its entities, those of the file first, in the order they were made.</summary>
    public ReadOnlySpan<Entity> Entities
    {
        get
        {
            return _map.Entities;
        }
    }

    public bool IsLoaded
    {
        get
        {
            return _loaded;
        }
    }

    /// <summary>The kinds in its file that nobody declared; their rows are kept and written back.</summary>
    public ReadOnlySpan<string> UnknownKinds
    {
        get
        {
            return CollectionsMarshal.AsSpan(_unknownKinds);
        }
    }

    public bool Contains(Entity entity)
    {
        return _map.Has(entity);
    }

    /// <summary><see cref="Entity.None"/> when no entity of this scene has the id.</summary>
    public Entity Find(EntityId id)
    {
        Entity entity = Names.Find(id);
        if (_map.Has(entity))
        {
            return entity;
        }

        return Entity.None;
    }

    internal void Add(Entity entity, SceneOriginType origin, string? template)
    {
        int row = _map.Add(entity);
        if (_origins.Length < _map.Capacity)
        {
            Array.Resize(ref _origins, _map.Capacity);
            Array.Resize(ref _templates, _map.Capacity);
        }

        _origins[row] = origin;
        _templates[row] = template;
    }

    internal void Remove(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            return;
        }

        int gap;
        int last;
        _map.Remove(entity, out gap, out last);
        _origins[gap] = _origins[last];
        _templates[gap] = _templates[last];
        _templates[last] = null;
    }

    internal SceneOriginType GetOrigin(int row)
    {
        return _origins[row];
    }

    /// <summary>The template a file's entry was placed from, or null.</summary>
    internal string? GetTemplate(int row)
    {
        return _templates[row];
    }

    internal int GetRow(Entity entity)
    {
        return _map.GetRow(entity);
    }

    /// <summary>The row kept of the kind for the entity goes, as its kind takes the entity's row again or another is kept in its place.</summary>
    internal void ForgetKept(EntityId entity, string kind)
    {
        for (int i = Kept.Count - 1; i >= 0; i--)
        {
            if (Kept[i].Entity == entity && string.Equals(Kept[i].Kind, kind, StringComparison.Ordinal))
            {
                Kept.RemoveAt(i);
            }
        }
    }

    internal void AddUnknownKind(string kind)
    {
        if (!_unknownKinds.Contains(kind))
        {
            _unknownKinds.Add(kind);
        }
    }

    internal void MarkUnloaded()
    {
        _loaded = false;
    }
}
