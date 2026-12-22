using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Numerics;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Interface.UI;
using Straylight.Framework.Interface.UI.Menus;
using Straylight.Framework.Texts;
using Straylight.Kits.Map;
using Straylight.Kits.Map.Markers;

namespace Straylight.Samples.Courtyard.Interface.Pages;

/// <summary>
/// The MAP page (Views/Pages/MapView.xaml): the plan of the map in use, its layers as storeys, its markers and the player, dragged and
/// zoomed; the chosen marker's card sets or clears the waypoint. Markers are read as the page shows; the player each frame.
/// </summary>
public sealed class MapContent : MenuContent
{
    /// <summary>The plan's width on the page, in its own pixels, whatever ground it covers.</summary>
    public const float PlanWidth = 1600;

    /// <summary>The scale bar's width, in the plan's pixels.</summary>
    public const float ScaleBar = 100;

    public const int MaxPins = 64;

    private static readonly PropertyChangedEventArgs AllChanged = new PropertyChangedEventArgs(string.Empty);
    private static readonly PropertyChangedEventArgs ZoomChanged = new PropertyChangedEventArgs(nameof(Zoom));
    private static readonly PropertyChangedEventArgs ScaleChanged = new PropertyChangedEventArgs(nameof(MarkerScale));
    private static readonly PropertyChangedEventArgs CenterChanged = new PropertyChangedEventArgs(nameof(Center));
    private static readonly PropertyChangedEventArgs PlayerXChanged = new PropertyChangedEventArgs(nameof(PlayerX));
    private static readonly PropertyChangedEventArgs PlayerYChanged = new PropertyChangedEventArgs(nameof(PlayerY));
    private static readonly PropertyChangedEventArgs PlayerAngleChanged = new PropertyChangedEventArgs(nameof(PlayerAngle));

    private readonly Game _game;
    private readonly Maps _maps;
    private readonly MapMarkerView[] _views = new MapMarkerView[MaxPins];
    private List<MapPin> _pins = new List<MapPin>();
    private List<MapStorey> _storeys = new List<MapStorey>();
    private MapDefinition? _map;
    private MapStorey? _storey;
    private MapPin? _chosen;
    private float _zoom = 1;
    private Noesis.Point _center;
    private float _height = PlanWidth;
    private float _playerX;
    private float _playerY;
    private float _playerAngle;
    private readonly float _width = PlanWidth;

    public MapContent(Game game, Maps maps)
    {
        _game = game;
        _maps = maps;
        Texts = new MapTexts(game.Texts);
        Note = game.Texts.Get(in CourtyardTexts.NoMap);
        TrackLabel = game.Texts.Get(in CourtyardTexts.Track);
        WaypointCommand = new UICommand(ToggleWaypoint);
        TrackChosenCommand = new UICommand(TrackChosen);
        ZoomInCommand = new UICommand(ZoomIn);
        ZoomOutCommand = new UICommand(ZoomOut);
        LocateCommand = new UICommand(Locate);
    }

    public MapTexts Texts { get; }

    /// <summary>The quests panel; null in a game with no story.</summary>
    public JournalModel? Journal { get; set; }

    public string Note { get; }

    public string TrackLabel { get; }

    public UICommand WaypointCommand { get; }

    public UICommand TrackChosenCommand { get; }

    public UICommand ZoomInCommand { get; }

    public UICommand ZoomOutCommand { get; }

    public UICommand LocateCommand { get; }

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
            return _width;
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
            if (_zoom == value)
            {
                return;
            }

            _zoom = value;
            Notify(ZoomChanged);
            Notify(ScaleChanged);
        }
    }

    /// <summary>Markers keep their size on screen whatever the zoom.</summary>
    public float MarkerScale
    {
        get
        {
            return 1 / MathF.Max(0.01f, _zoom);
        }
    }

    public Noesis.Point Center
    {
        get
        {
            return _center;
        }

        set
        {
            _center = value;
            Notify(CenterChanged);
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

    public MapPin? Chosen
    {
        get
        {
            return _chosen;
        }
    }

    public bool IsChosenTracked
    {
        get
        {
            return _chosen is not null && _chosen.IsTracked;
        }
    }

    public string CardKind
    {
        get
        {
            return Texts.Place;
        }
    }

    public string CardTitle
    {
        get
        {
            if (_chosen is null)
            {
                return string.Empty;
            }

            return _chosen.Name;
        }
    }

    public string CardLine
    {
        get
        {
            if (_storey is null)
            {
                return string.Empty;
            }

            return _storey.Name;
        }
    }

    public string CardAway
    {
        get
        {
            if (_chosen is null || _maps.Navigator.IsNone)
            {
                return string.Empty;
            }

            Vector3 from = _game.Transforms.GetWorldPosition(_maps.Navigator);
            Vector3 to = _game.Transforms.GetWorldPosition(_chosen.Marker);
            float metres = Vector3.Distance(from, to);
            return metres.ToString("0", CultureInfo.InvariantCulture) + " m";
        }
    }

    public string WaypointLabel
    {
        get
        {
            if (IsChosenTracked)
            {
                return _game.Texts.Get(in CourtyardTexts.ClearWaypoint);
            }

            return _game.Texts.Get(in CourtyardTexts.SetWaypoint);
        }
    }

    public string ScaleText
    {
        get
        {
            if (_map is null || _storey is null)
            {
                return string.Empty;
            }

            float metres = ScaleBar / PlanWidth * _map.Layers[_storey.Index].Width;
            return metres.ToString("0", CultureInfo.InvariantCulture) + " m";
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
        _chosen = null;
        _storeys = new List<MapStorey>();
        _storey = null;
        if (_map is not null)
        {
            MapLayer? here = _maps.Layer;
            for (int i = 0; i < _map.Layers.Length; i++)
            {
                MapLayer layer = _map.Layers[i];
                string number = (i + 1).ToString(CultureInfo.InvariantCulture);
                string name = _game.Texts.Get(in layer.DisplayName);
                string? picture = null;
                if (layer.Image.Length > 0)
                {
                    picture = layer.Image;
                }

                MapStorey storey = new MapStorey(this, i, number, name, picture);
                storey.SetHere(ReferenceEquals(layer, here));
                _storeys.Add(storey);
                if (ReferenceEquals(layer, here) || _storey is null)
                {
                    _storey = storey;
                }
            }
        }

        if (_storey is not null)
        {
            _storey.SetChosen(true);
            MapLayer shown = _map!.Layers[_storey.Index];
            float depth = MathF.Max(1, shown.Bounds[3] - shown.Bounds[1]);
            _height = PlanWidth * depth / shown.Width;
        }

        ReadPins();
        ReadPlayer();
        Notify(AllChanged);
        Locate();
    }

    public override void Refresh()
    {
        ReadPlayer();
    }

    /// <summary>Shows the layer of the map as the plan; its markers show only on the player's own layer.</summary>
    public void ShowStorey(int index)
    {
        if (_map is null || index < 0 || index >= _storeys.Count)
        {
            return;
        }

        for (int i = 0; i < _storeys.Count; i++)
        {
            _storeys[i].SetChosen(i == index);
        }

        _storey = _storeys[index];
        ReadPins();
        Notify(AllChanged);
    }

    /// <summary>Chooses the pin, its card shown.</summary>
    public void Choose(MapPin pin)
    {
        if (_chosen is not null)
        {
            _chosen.SetChosen(false);
        }

        _chosen = pin;
        pin.SetChosen(true);
        Notify(AllChanged);
    }

    private void ReadPins()
    {
        _pins = new List<MapPin>();
        if (_storey is null || !_storey.IsHere)
        {
            return;
        }

        Span<MapMarkerView> views = _views;
        int count = _maps.GetMapMarkers(views);
        for (int i = 0; i < count; i++)
        {
            ref MapMarkerView view = ref views[i];
            string name = _game.Texts.Get(in view.Name);
            MapPin pin = new MapPin(this, view.Marker, view.Place.X * PlanWidth, view.Place.Y * _height, name, view.Tracked);
            _pins.Add(pin);
        }
    }

    private void ReadPlayer()
    {
        Entity navigator = _maps.Navigator;
        if (_map is null || _storey is null || navigator.IsNone || !_game.Entities.IsAlive(navigator))
        {
            return;
        }

        MapLayer layer = _map.Layers[_storey.Index];
        Vector3 place = _game.Transforms.GetWorldPosition(navigator);
        Vector2 picture = layer.ToPicture(place);
        Quaternion rotation = _game.Transforms.GetWorldRotation(navigator);
        Vector3 forward = Vector3.Transform(Vector3.UnitZ, rotation);
        float angle = Maps.GetBearing(forward) * (180 / MathF.PI);
        SetFloat(ref _playerX, picture.X * PlanWidth, PlayerXChanged);
        SetFloat(ref _playerY, picture.Y * _height, PlayerYChanged);
        SetFloat(ref _playerAngle, angle, PlayerAngleChanged);
    }

    private void SetFloat(ref float field, float value, PropertyChangedEventArgs changed)
    {
        if (field == value)
        {
            return;
        }

        field = value;
        Notify(changed);
    }

    private void ToggleWaypoint()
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

        UpdateTracked();
    }

    private void TrackChosen()
    {
        if (_chosen is null)
        {
            return;
        }

        _maps.Track(_chosen.Marker);
        UpdateTracked();
    }

    private void UpdateTracked()
    {
        Entity tracked = _maps.Tracked;
        for (int i = 0; i < _pins.Count; i++)
        {
            _pins[i].SetTracked(_pins[i].Marker == tracked);
        }

        Notify(AllChanged);
    }

    private void ZoomIn()
    {
        Zoom = MathF.Min(3, _zoom * 1.25f);
    }

    private void ZoomOut()
    {
        Zoom = MathF.Max(0.5f, _zoom / 1.25f);
    }

    private void Locate()
    {
        if (IsPlayerShown)
        {
            Center = new Noesis.Point(_playerX, _playerY);
        }
        else
        {
            Center = new Noesis.Point(PlanWidth / 2, _height / 2);
        }
    }
}
