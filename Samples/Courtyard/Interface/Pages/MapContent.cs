using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Texts;
using Straylight.Framework.UI.Menus;
using Straylight.Kits.Map;
using Straylight.Kits.Map.Markers;

namespace Straylight.Samples.Courtyard.Interface.Pages;

/// <summary>
/// The MAP page (Pages/Map.slview): the plan of the map in use, its layers as storeys, its markers and the player, dragged and
/// zoomed; the chosen marker's card sets or clears the waypoint. Markers are read as the page shows; the player each frame.
/// </summary>
public sealed partial class MapContent : MenuContent
{
    /// <summary>The plan's width on the page, in its own pixels, whatever ground it covers.</summary>
    public const float PlanWidth = 1600;

    /// <summary>The scale bar's width, in the plan's pixels.</summary>
    public const float ScaleBar = 100;

    public const int MaxPins = 64;

    private const float LeastZoom = 0.5f;
    private const float MostZoom = 3;
    private const float ZoomStep = 1.25f;

    private readonly Game _game;
    private readonly Maps _maps;
    private readonly MapMarkerView[] _views = new MapMarkerView[MaxPins];
    private List<MapPin> _pins = new List<MapPin>();
    private List<MapStorey> _storeys = new List<MapStorey>();
    private MapDefinition? _map;
    private MapStorey? _storey;
    private MapPin? _chosen;
    private float _zoom = 1;
    private Vector2 _center;
    private float _height = PlanWidth;
    private float _playerX;
    private float _playerY;
    private float _playerAngle;

    public MapContent(Game game, Maps maps)
    {
        _game = game;
        _maps = maps;
    }

    /// <summary>The quests panel; null in a game with no story.</summary>
    public JournalModel? Journal { get; set; }

    public bool HasMap
    {
        get
        {
            return _map is not null;
        }
    }

    public float Width
    {
        get
        {
            return PlanWidth;
        }
    }

    public float Height
    {
        get
        {
            return _height;
        }
    }

    public float Zoom
    {
        get
        {
            return _zoom;
        }

        set
        {
            Set(ref _zoom, value);
        }
    }

    /// <summary>Markers keep their size on screen whatever the zoom.</summary>
    public float MarkerScale
    {
        get
        {
            return 1 / _zoom;
        }
    }

    /// <summary>The point of the plan at the page's middle.</summary>
    public Vector2 Center
    {
        get
        {
            return _center;
        }

        set
        {
            _center = value;
            Changed();
        }
    }

    public MapStorey? Storey
    {
        get
        {
            return _storey;
        }
    }

    public List<MapStorey> Storeys
    {
        get
        {
            return _storeys;
        }
    }

    public List<MapPin> Markers
    {
        get
        {
            return _pins;
        }
    }

    public bool IsPlayerShown
    {
        get
        {
            return _storey is not null && _storey.IsHere;
        }
    }

    public float PlayerX
    {
        get
        {
            return _playerX;
        }
    }

    public float PlayerY
    {
        get
        {
            return _playerY;
        }
    }

    /// <summary>Where the player looks, in degrees clockwise from north (up).</summary>
    public float PlayerAngle
    {
        get
        {
            return _playerAngle;
        }
    }

    /// <summary>The marker whose card shows; null for none.</summary>
    public MapPin? Chosen
    {
        get
        {
            return _chosen;
        }

        set
        {
            if (_chosen is not null)
            {
                _chosen.IsChosen = false;
            }

            if (value is not null)
            {
                value.IsChosen = true;
            }

            Set(ref _chosen, value);
        }
    }

    /// <summary>How far the chosen marker is from the player, in metres.</summary>
    public float Away
    {
        get
        {
            if (_chosen is null || _game.Player.IsNone)
            {
                return 0;
            }

            Vector3 from = _game.Transforms.GetWorldPosition(_game.Player);
            Vector3 to = _game.Transforms.GetWorldPosition(_chosen.Marker);
            return Vector3.Distance(from, to);
        }
    }

    public LocalizedText WaypointLabel
    {
        get
        {
            if (_chosen is not null && _chosen.IsTracked)
            {
                return CourtyardTexts.ClearWaypoint;
            }

            return CourtyardTexts.SetWaypoint;
        }
    }

    /// <summary>What the scale bar covers, in metres.</summary>
    public float ScaleMetres
    {
        get
        {
            if (_map is null || _storey is null)
            {
                return 0;
            }

            return ScaleBar / PlanWidth * _map.Layers[_storey.Index].Width;
        }
    }

    public float ScaleWidth
    {
        get
        {
            return ScaleBar * _zoom;
        }
    }

    public override void Show()
    {
        if (Journal is not null)
        {
            Journal.Fill();
        }

        _map = _maps.Map;
        _storeys = new List<MapStorey>();
        _storey = null;
        if (_map is not null)
        {
            MapLayer? here = _maps.Layer;
            for (int i = 0; i < _map.Layers.Length; i++)
            {
                MapLayer layer = _map.Layers[i];
                MapStorey storey = new MapStorey(i, layer.DisplayName, layer.Image, layer == here);
                _storeys.Add(storey);
                if (layer == here || _storey is null)
                {
                    _storey = storey;
                }
            }
        }

        if (_storey is not null)
        {
            ShowStorey(_storey);
        }

        ReadPlayer();
        Locate();
    }

    public override void Refresh()
    {
        ReadPlayer();
    }

    /// <summary>Shows the layer of the map as the plan; the markers show only on the player's own.</summary>
    public void ShowStorey(MapStorey storey)
    {
        for (int i = 0; i < _storeys.Count; i++)
        {
            _storeys[i].IsChosen = _storeys[i] == storey;
        }

        MapLayer layer = _map!.Layers[storey.Index];
        float depth = MathF.Max(1, layer.Bounds[3] - layer.Bounds[1]);
        _height = PlanWidth * depth / layer.Width;
        _storey = storey;
        ReadPins();
        Changed();
    }

    /// <summary>Has the chosen marker be the waypoint, or no more.</summary>
    public void ToggleWaypoint()
    {
        if (_chosen is null)
        {
            return;
        }

        if (_chosen.IsTracked)
        {
            _maps.ClearWaypoint();
        }
        else
        {
            _maps.Track(_chosen.Marker);
        }

        ReadTracked();
    }

    public void TrackChosen()
    {
        if (_chosen is not null)
        {
            _maps.Track(_chosen.Marker);
            ReadTracked();
        }
    }

    public void ZoomIn()
    {
        Zoom = MathF.Min(MostZoom, _zoom * ZoomStep);
    }

    public void ZoomOut()
    {
        Zoom = MathF.Max(LeastZoom, _zoom / ZoomStep);
    }

    /// <summary>Has the player at the page's middle, or the plan's on a storey without the player.</summary>
    public void Locate()
    {
        Center = new Vector2(PlanWidth / 2, _height / 2);
        if (IsPlayerShown)
        {
            Center = new Vector2(_playerX, _playerY);
        }
    }

    private void ReadPins()
    {
        Chosen = null;
        _pins = new List<MapPin>();
        if (!IsPlayerShown)
        {
            return;
        }

        Span<MapMarkerView> views = _views;
        int count = _maps.GetMapMarkers(views);
        for (int i = 0; i < count; i++)
        {
            ref MapMarkerView view = ref views[i];
            MapPin pin = new MapPin(view.Marker, view.Place.X * PlanWidth, view.Place.Y * _height, view.Name, view.Tracked);
            _pins.Add(pin);
        }
    }

    private void ReadTracked()
    {
        for (int i = 0; i < _pins.Count; i++)
        {
            _pins[i].IsTracked = _pins[i].Marker == _maps.Tracked;
        }

        Changed();
    }

    private void ReadPlayer()
    {
        Entity player = _game.Player;
        if (_map is null || _storey is null || player.IsNone)
        {
            return;
        }

        Vector3 place = _game.Transforms.GetWorldPosition(player);
        Vector2 picture = _map.Layers[_storey.Index].ToPicture(place);
        Quaternion rotation = _game.Transforms.GetWorldRotation(player);
        Vector3 forward = Vector3.Transform(Vector3.UnitZ, rotation);
        Set(ref _playerX, picture.X * PlanWidth);
        Set(ref _playerY, picture.Y * _height);
        Set(ref _playerAngle, Maps.GetBearing(forward) * (180 / MathF.PI));
    }
}
