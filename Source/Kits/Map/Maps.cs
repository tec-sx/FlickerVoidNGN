using System;
using System.Numerics;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Events;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;
using Straylight.Kits.Map.Markers;

namespace Straylight.Kits.Map;

/// <summary>
/// The maps of a game, ported from the old engine's: the map and layer in use where the navigator stands, points of interest found
/// by coming near (their fact set) or by an effect, shown while their conditions hold, a waypoint (a marker tracked or a point), and
/// what a map, a minimap and a compass show of them. Each change is told in the kit's event list.
/// </summary>
public sealed class Maps
{
    public readonly MapMarkerKind Markers;
    public readonly EventList<MapEvent> Events;

    private readonly Game _game;
    private Entity _navigator;
    private MapDefinition? _map;
    private int _layer = -1;
    private Entity _tracked;
    private EntityId _trackedId;
    private bool _hasPoint;
    private Vector3 _point;

    public Maps(Game game, MapMarkerKind markers, EventList<MapEvent> events)
    {
        _game = game;
        Markers = markers;
        Events = events;
    }

    /// <summary>The one whose place the maps are read from; none for nobody.</summary>
    public Entity Navigator
    {
        get
        {
            return _navigator;
        }

        set
        {
            _navigator = value;
        }
    }

    /// <summary>The map in use; null where none covers the navigator.</summary>
    public MapDefinition? Map
    {
        get
        {
            return _map;
        }
    }

    /// <summary>The layer of the map in use; null where none.</summary>
    public MapLayer? Layer
    {
        get
        {
            if (_map is null || _layer < 0)
            {
                return null;
            }

            return _map.Layers[_layer];
        }
    }

    /// <summary>The marker tracked as the waypoint; none when there is none, its scene is not loaded or the waypoint is a point.</summary>
    public Entity Tracked
    {
        get
        {
            return _tracked;
        }
    }

    /// <summary>Where the waypoint is; false when there is none.</summary>
    public bool TryGetWaypoint(out Vector3 point)
    {
        point = _point;
        if (_hasPoint)
        {
            return true;
        }

        if (!_tracked.IsNone && _game.Entities.IsAlive(_tracked))
        {
            point = _game.Transforms.GetWorldPosition(_tracked);
            return true;
        }

        return false;
    }

    /// <summary>The marker's name: its own label, else its definition's.</summary>
    public LocalizedText GetName(Entity marker)
    {
        int at;
        if (!Markers.Table.TryGetRow(marker, out at))
        {
            return LocalizedText.Empty;
        }

        MapMarker row = Markers.Table.Rows[at];
        if (!row.Label.IsEmpty)
        {
            return row.Label;
        }

        return row.Definition.Name;
    }

    public bool IsDiscovered(Entity marker)
    {
        int at;
        return Markers.Table.TryGetRow(marker, out at) && Markers.Table.Rows[at].Discovered;
    }

    public bool IsVisible(Entity marker)
    {
        int at;
        return Markers.Table.TryGetRow(marker, out at) && Markers.Table.Rows[at].Visible;
    }

    /// <summary>Marks the marker found (its fact set); false when it has no row or was found already.</summary>
    public bool Discover(Entity marker)
    {
        int at;
        if (!Markers.Table.TryGetRow(marker, out at))
        {
            return false;
        }

        ref MapMarker row = ref Markers.Table.Rows[at];
        if (row.Discovered)
        {
            return false;
        }

        row.Discovered = true;
        _game.RuleChanges.Move();
        if (!row.DiscoveredFact.IsNone)
        {
            _game.Facts.Set(row.DiscoveredFact, FactValue.From(true));
        }

        Tell(MapEventType.Discovered, marker);
        return true;
    }

    public void SetEnabled(Entity marker, bool enabled)
    {
        int at;
        if (Markers.Table.TryGetRow(marker, out at))
        {
            Markers.Table.Rows[at].Enabled = enabled;
        }
    }

    /// <summary>Makes the marker the waypoint, found if it was not.</summary>
    public void Track(Entity marker)
    {
        Discover(marker);
        _tracked = marker;
        _trackedId = _game.Names.GetId(marker);
        _hasPoint = false;
        Tell(MapEventType.WaypointChanged, marker);
    }

    /// <summary>Makes a point the waypoint, as a player's pin on the map.</summary>
    public void SetWaypoint(Vector3 point)
    {
        _tracked = Entity.None;
        _trackedId = default;
        _hasPoint = true;
        _point = point;
        Tell(MapEventType.WaypointChanged, Entity.None);
    }

    public void ClearWaypoint()
    {
        bool had = _hasPoint || !_tracked.IsNone || !_trackedId.IsNone;
        _tracked = Entity.None;
        _trackedId = default;
        _hasPoint = false;
        if (had)
        {
            Tell(MapEventType.WaypointChanged, Entity.None);
        }
    }

    /// <summary>One frame: the map in use, markers found by coming near, and which show.</summary>
    public void Update()
    {
        bool hasPlace = !_navigator.IsNone && _game.Entities.IsAlive(_navigator);
        Vector3 place = Vector3.Zero;
        if (hasPlace)
        {
            place = _game.Transforms.GetWorldPosition(_navigator);
        }

        FindMap(hasPlace, place);
        FindTracked();
        Span<MapMarker> rows = Markers.Table.Rows;
        ReadOnlySpan<Entity> entities = Markers.Table.Entities;
        for (int i = 0; i < rows.Length; i++)
        {
            Entity marker = entities[i];
            if (hasPlace && rows[i].Enabled && !rows[i].Discovered)
            {
                Vector3 to = _game.Transforms.GetWorldPosition(marker) - place;
                float height = rows[i].Definition.DiscoverHeight;
                bool level = height <= 0 || MathF.Abs(to.Y) <= height;
                to.Y = 0;
                if (level && to.Length() <= rows[i].Definition.DiscoverRadius)
                {
                    Discover(marker);
                    rows = Markers.Table.Rows;
                }
            }

            bool visible = rows[i].Enabled && rows[i].Discovered;
            if (visible)
            {
                RuleContext context = new RuleContext(_navigator, marker, _game.Facts, _game.EntityTags, _game.Entities);
                visible = rows[i].Definition.VisibleWhen.Evaluate(in context);
            }

            if (visible != rows[i].Visible)
            {
                rows[i].Visible = visible;
                MapEventType type = MapEventType.Hidden;
                if (visible)
                {
                    type = MapEventType.Shown;
                }

                Tell(type, marker);
            }
        }
    }

    /// <summary>Finds the tracked marker again as its scene is loaded once more, by its id.</summary>
    private void FindTracked()
    {
        if (_trackedId.IsNone || _game.Entities.IsAlive(_tracked))
        {
            return;
        }

        _tracked = _game.Names.Find(_trackedId);
    }

    private void FindMap(bool hasPlace, Vector3 place)
    {
        MapDefinition? best = null;
        int bestLayer = -1;
        if (hasPlace)
        {
            ReadOnlySpan<MapDefinition> maps = _game.Definitions.All<MapDefinition>();
            RuleContext context = new RuleContext(_navigator, Entity.None, _game.Facts, _game.EntityTags, _game.Entities);
            for (int i = 0; i < maps.Length; i++)
            {
                MapDefinition map = maps[i];
                if (best is not null && map.Priority <= best.Priority)
                {
                    continue;
                }

                int layer = map.FindLayerAt(place);
                if (layer >= 0 && map.AvailableWhen.Evaluate(in context))
                {
                    best = map;
                    bestLayer = layer;
                }
            }
        }

        if (best == _map && bestLayer == _layer)
        {
            return;
        }

        _map = best;
        _layer = bestLayer;
        MapEvent told = new MapEvent();
        told.Type = MapEventType.MapChanged;
        told.Map = best;
        told.Layer = bestLayer;
        Events.Add(in told);
    }

    /// <summary>The markers shown on the map in use, each where it lies on the layer's picture; returns how many were written.</summary>
    public int GetMapMarkers(Span<MapMarkerView> into)
    {
        MapLayer? layer = Layer;
        if (layer is null)
        {
            return 0;
        }

        int count = 0;
        Span<MapMarker> rows = Markers.Table.Rows;
        ReadOnlySpan<Entity> entities = Markers.Table.Entities;
        for (int i = 0; i < rows.Length && count < into.Length; i++)
        {
            if (!rows[i].Visible || !rows[i].Definition.OnMap)
            {
                continue;
            }

            Vector3 point = _game.Transforms.GetWorldPosition(entities[i]);
            if (!layer.Contains(point))
            {
                continue;
            }

            ref MapMarkerView view = ref into[count];
            view.Marker = entities[i];
            view.Place = layer.ToPicture(point);
            view.Name = GetName(entities[i]);
            view.Icon = rows[i].Definition.Icon;
            view.Priority = rows[i].Definition.Priority;
            view.Tracked = entities[i] == _tracked;
            count++;
        }

        return count;
    }

    /// <summary>
    /// The markers a compass shows from the navigator, facing the way given (the camera's or the navigator's), each at its bearing
    /// from it, the waypoint among them; returns how many were written.
    /// </summary>
    public int GetCompass(Span<CompassMark> into, Vector3 facing)
    {
        if (_navigator.IsNone || !_game.Entities.IsAlive(_navigator))
        {
            return 0;
        }

        Vector3 place = _game.Transforms.GetWorldPosition(_navigator);
        float heading = GetBearing(facing);
        int count = 0;
        Span<MapMarker> rows = Markers.Table.Rows;
        ReadOnlySpan<Entity> entities = Markers.Table.Entities;
        for (int i = 0; i < rows.Length && count < into.Length; i++)
        {
            bool tracked = entities[i] == _tracked;
            if (!tracked && (!rows[i].Visible || !rows[i].Definition.OnCompass))
            {
                continue;
            }

            Vector3 to = _game.Transforms.GetWorldPosition(entities[i]) - place;
            to.Y = 0;
            float distance = to.Length();
            float range = rows[i].Definition.CompassRange;
            if (!tracked && range > 0 && distance > range)
            {
                continue;
            }

            ref CompassMark mark = ref into[count];
            mark.Marker = entities[i];
            mark.Bearing = Wrap(GetBearing(to) - heading);
            mark.Distance = distance;
            mark.Icon = rows[i].Definition.Icon;
            mark.Tracked = tracked;
            count++;
        }

        Vector3 point;
        if (_hasPoint && count < into.Length && TryGetWaypoint(out point))
        {
            Vector3 to = point - place;
            to.Y = 0;
            ref CompassMark mark = ref into[count];
            mark.Marker = Entity.None;
            mark.Bearing = Wrap(GetBearing(to) - heading);
            mark.Distance = to.Length();
            mark.Icon = null;
            mark.Tracked = true;
            count++;
        }

        return count;
    }

    /// <summary>The bearing of a way on the ground: 0 north (-Z), a quarter turn east (+X), clockwise from above.</summary>
    public static float GetBearing(Vector3 way)
    {
        return MathF.Atan2(way.X, -way.Z);
    }

    private static float Wrap(float angle)
    {
        float turned = angle;
        while (turned > MathF.PI)
        {
            turned -= 2 * MathF.PI;
        }

        while (turned < -MathF.PI)
        {
            turned += 2 * MathF.PI;
        }

        return turned;
    }

    /// <summary>The waypoint for a save: the tracked marker's id, else the point.</summary>
    public void Save(Straylight.Framework.Saves.SaveWriter writer)
    {
        writer.Write(_trackedId);
        writer.Write(_hasPoint);
        writer.Write(_point.X);
        writer.Write(_point.Y);
        writer.Write(_point.Z);
    }

    public void Load(ref Straylight.Framework.Saves.SaveReader reader)
    {
        _trackedId = reader.ReadId();
        _tracked = _game.Names.Find(_trackedId);
        _hasPoint = reader.ReadBool();
        float x = reader.ReadNumber();
        float y = reader.ReadNumber();
        float z = reader.ReadNumber();
        _point = new Vector3(x, y, z);
    }

    public void Reset()
    {
        _tracked = Entity.None;
        _trackedId = default;
        _hasPoint = false;
        _map = null;
        _layer = -1;
    }

    private void Tell(MapEventType type, Entity marker)
    {
        MapEvent told = new MapEvent();
        told.Type = type;
        told.Marker = marker;
        told.Map = _map;
        told.Layer = _layer;
        Events.Add(in told);
    }
}
