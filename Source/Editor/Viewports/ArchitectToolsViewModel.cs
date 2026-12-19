using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Architect;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Menus;
using Straylight.Extensions.Gameplay.Architect.Making;
using Straylight.Extensions.Gameplay.Architect.Plans;

namespace Straylight.Editor.Viewports;

/// <summary>
/// The Architect's Tool tab and Parts list: the Building tool's settings while a shape is drawn, and inside a building the picked
/// wall's, opening's, corner's or room's numbers, the storey's, the new opening's and the fittings of the packs. A number typed is one
/// undo step, written to the building's row at once.
/// </summary>
public sealed partial class ArchitectToolsViewModel : ObservableObject
{
    private readonly ViewportViewModel _viewport;
    private readonly List<FittingChoice> _fittings = new List<FittingChoice>();
    private bool _refreshing;
    private BuildingDrawType _nextDrawType;
    private int _fittingIndex = -1;
    private int _partIndex = -1;

    public ArchitectToolsViewModel(ViewportViewModel viewport)
    {
        _viewport = viewport;
    }

    /// <summary>The parts of the building entered, as the Parts list shows them.</summary>
    public ObservableCollection<ArchitectPart> Parts { get; } = new ObservableCollection<ArchitectPart>();

    /// <summary>The names of the fittings the packs offer, for the Fitting tool's list.</summary>
    public ObservableCollection<string> FittingNames { get; } = new ObservableCollection<string>();

    /// <summary>How the next building is drawn, kept from the last.</summary>
    public BuildingDrawType NextDrawType
    {
        get { return _nextDrawType; }
    }

    public bool HasToolOptions
    {
        get { return _viewport.IsArchitect || _viewport.IsDrawingBuilding; }
    }

    public bool IsDrawing
    {
        get { return _viewport.IsDrawingBuilding; }
    }

    public bool IsInside
    {
        get { return _viewport.IsArchitect; }
    }

    public string DrawSummary
    {
        get
        {
            BuildingDrawMode? draw = _viewport.BuildingDraw;
            if (draw is null)
            {
                return string.Empty;
            }

            return draw.Summary;
        }
    }

    public bool IsCorners
    {
        get { return _nextDrawType == BuildingDrawType.Corners; }
        set
        {
            if (value)
            {
                SetDrawType(BuildingDrawType.Corners);
            }
        }
    }

    public bool IsRectangle
    {
        get { return _nextDrawType == BuildingDrawType.Rectangle; }
        set
        {
            if (value)
            {
                SetDrawType(BuildingDrawType.Rectangle);
            }
        }
    }

    public double DrawWall
    {
        get
        {
            BuildingDrawMode? draw = GetDraw();
            if (draw is null)
            {
                return 0.3;
            }

            return draw.Wall;
        }
        set
        {
            BuildingDrawMode? draw = GetDraw();
            if (draw is not null && !_refreshing)
            {
                draw.Wall = (float)Math.Max(value, 0.05);
            }
        }
    }

    public double DrawFloor
    {
        get
        {
            BuildingDrawMode? draw = GetDraw();
            if (draw is null)
            {
                return 0.2;
            }

            return draw.Floor;
        }
        set
        {
            BuildingDrawMode? draw = GetDraw();
            if (draw is not null && !_refreshing)
            {
                draw.Floor = (float)Math.Max(value, 0);
            }
        }
    }

    public bool SnapsRightAngles
    {
        get
        {
            BuildingDrawMode? draw = GetDraw();
            return draw is null || draw.SnapsRightAngles;
        }
        set
        {
            BuildingDrawMode? draw = GetDraw();
            if (draw is not null)
            {
                draw.SnapsRightAngles = value;
            }
        }
    }

    /// <summary>The name and place of the part picked, or the building's when none is.</summary>
    public string PartTitle
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            if (mode is null)
            {
                return "Building";
            }

            PlanWall? wall = mode.SelectedWall;
            if (wall is not null)
            {
                return ArchitectMode.WallName(wall);
            }

            PlanOpening? opening = mode.SelectedOpening;
            if (opening is not null)
            {
                return mode.OpeningName(opening);
            }

            if (mode.SelectedCorner is not null)
            {
                return "Corner " + mode.SelectedId.ToString(CultureInfo.InvariantCulture);
            }

            PlanRoom? room = mode.SelectedRoom;
            if (room is not null)
            {
                return room.Name;
            }

            return mode.Building.Name;
        }
    }

    public string PartDetail
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            if (mode is null)
            {
                return "New";
            }

            PlanWall? wall = mode.SelectedWall;
            if (wall is not null)
            {
                return wall.Outside ? "Outside wall" : "Inside wall";
            }

            if (mode.SelectedOpening is not null)
            {
                return "Opening";
            }

            if (mode.SelectedCorner is not null)
            {
                return "Corner";
            }

            if (mode.SelectedRoom is not null)
            {
                return "Room";
            }

            return "Building";
        }
    }

    public bool ShowsWall
    {
        get { return GetWall() is not null; }
    }

    public string WallLength
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            PlanWall? wall = GetWall();
            Vector2Pair line;
            if (mode is null || wall is null || !TryGetLine(mode, wall, out line))
            {
                return string.Empty;
            }

            float length = System.Numerics.Vector2.Distance(line.Start, line.End);
            return Metres(length) + " m";
        }
    }

    /// <summary>The wall's own thickness; the building's for a wall with none.</summary>
    public double WallThickness
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            PlanWall? wall = GetWall();
            if (mode is null || wall is null)
            {
                return 0;
            }

            return mode.Plan.GetThickness(wall);
        }
        set
        {
            PlanWall? wall = GetWall();
            if (wall is null || _refreshing)
            {
                return;
            }

            wall.Thickness = (float)Math.Max(value, 0.02);
            Apply("Set " + ArchitectMode.WallName(wall) + "'s thickness");
        }
    }

    /// <summary>Whether the wall goes up to the storey's height, with no height of its own.</summary>
    public bool IsWallToCeiling
    {
        get
        {
            PlanWall? wall = GetWall();
            return wall is null || wall.Height <= 0;
        }
        set
        {
            PlanWall? wall = GetWall();
            ArchitectMode? mode = _viewport.Architect;
            if (wall is null || mode is null || _refreshing || value == (wall.Height <= 0))
            {
                return;
            }

            wall.Height = value ? 0 : mode.Storey.Height / 2;
            Apply("Set " + ArchitectMode.WallName(wall) + "'s height");
        }
    }

    public double WallHeight
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            PlanWall? wall = GetWall();
            if (mode is null || wall is null)
            {
                return 0;
            }

            return BuildingPlan.GetHeight(mode.Storey, wall);
        }
        set
        {
            PlanWall? wall = GetWall();
            if (wall is null || _refreshing)
            {
                return;
            }

            wall.Height = (float)Math.Max(value, ArchitectMode.LowestWall);
            Apply("Set " + ArchitectMode.WallName(wall) + "'s height");
        }
    }

    public bool ShowsOpening
    {
        get { return GetOpening() is not null; }
    }

    public double OpeningWidth
    {
        get
        {
            PlanOpening? opening = GetOpening();
            if (opening is null)
            {
                return 0;
            }

            return opening.Width;
        }
        set
        {
            PlanOpening? opening = GetOpening();
            if (opening is not null && !_refreshing)
            {
                opening.Width = (float)Math.Max(value, 0.1);
                Apply("Set the opening's width");
            }
        }
    }

    public double OpeningHeight
    {
        get
        {
            PlanOpening? opening = GetOpening();
            if (opening is null)
            {
                return 0;
            }

            return opening.Height;
        }
        set
        {
            PlanOpening? opening = GetOpening();
            if (opening is not null && !_refreshing)
            {
                opening.Height = (float)Math.Max(value, 0.1);
                Apply("Set the opening's height");
            }
        }
    }

    public double OpeningAlong
    {
        get
        {
            PlanOpening? opening = GetOpening();
            if (opening is null)
            {
                return 0;
            }

            return opening.Along;
        }
        set
        {
            PlanOpening? opening = GetOpening();
            if (opening is not null && !_refreshing)
            {
                opening.Along = (float)value;
                Apply("Slide the opening");
            }
        }
    }

    /// <summary>Bottom, top or free, as the anchor's list shows them.</summary>
    public int AnchorIndex
    {
        get
        {
            PlanOpening? opening = GetOpening();
            if (opening is null)
            {
                return 0;
            }

            return (int)opening.Anchor;
        }
        set
        {
            PlanOpening? opening = GetOpening();
            if (opening is not null && !_refreshing && value >= 0 && value <= (int)OpeningAnchorType.Free)
            {
                opening.Anchor = (OpeningAnchorType)value;
                Apply("Set the opening's anchor");
            }
        }
    }

    public bool IsFree
    {
        get
        {
            PlanOpening? opening = GetOpening();
            return opening is not null && opening.Anchor == OpeningAnchorType.Free;
        }
    }

    public double OpeningLift
    {
        get
        {
            PlanOpening? opening = GetOpening();
            if (opening is null)
            {
                return 0;
            }

            return opening.Lift;
        }
        set
        {
            PlanOpening? opening = GetOpening();
            if (opening is not null && !_refreshing)
            {
                opening.Lift = (float)Math.Max(value, 0);
                Apply("Set the opening's lift");
            }
        }
    }

    /// <summary>The four corners' sizes, 0 square to 1 the most that fits: top left, top right, bottom right, bottom left.</summary>
    public double TopLeft
    {
        get { return GetCorner(0); }
        set { SetCorner(0, value); }
    }

    public double TopRight
    {
        get { return GetCorner(1); }
        set { SetCorner(1, value); }
    }

    public double BottomRight
    {
        get { return GetCorner(2); }
        set { SetCorner(2, value); }
    }

    public double BottomLeft
    {
        get { return GetCorner(3); }
        set { SetCorner(3, value); }
    }

    /// <summary>Whether a change to one top corner sets the other, so an arch stays even.</summary>
    [ObservableProperty]
    public partial bool LinksTop { get; set; } = true;

    /// <summary>The corners' profile: round, pointed, straight or scooped, as the profile list shows them.</summary>
    public int ProfileIndex
    {
        get
        {
            PlanOpening? opening = GetOpening();
            if (opening is null)
            {
                return 0;
            }

            return (int)opening.Corners[0].Profile;
        }
        set
        {
            PlanOpening? opening = GetOpening();
            if (opening is null || _refreshing || value < 0)
            {
                return;
            }

            for (int i = 0; i < PlanOpening.CornerCount; i++)
            {
                OpeningCorner corner = opening.Corners[i];
                corner.Profile = (CornerProfileType)value;
                opening.Corners[i] = corner;
            }

            Apply("Set the opening's corners");
        }
    }

    public bool ShowsRoom
    {
        get { return GetRoom() is not null; }
    }

    public string RoomName
    {
        get
        {
            PlanRoom? room = GetRoom();
            if (room is null)
            {
                return string.Empty;
            }

            return room.Name;
        }
        set
        {
            PlanRoom? room = GetRoom();
            if (room is not null && !_refreshing && value.Length > 0)
            {
                room.Name = value;
                Apply("Rename the room");
            }
        }
    }

    public double RoomAmbient
    {
        get
        {
            PlanRoom? room = GetRoom();
            if (room is null)
            {
                return 0;
            }

            return room.Ambient;
        }
        set
        {
            PlanRoom? room = GetRoom();
            if (room is not null && !_refreshing)
            {
                room.Ambient = (float)Math.Clamp(value, 0, 1);
                Apply("Set the room's light");
            }
        }
    }

    public double RoomOutsideMuted
    {
        get
        {
            PlanRoom? room = GetRoom();
            if (room is null)
            {
                return 0;
            }

            return room.OutsideMuted;
        }
        set
        {
            PlanRoom? room = GetRoom();
            if (room is not null && !_refreshing)
            {
                room.OutsideMuted = (float)Math.Clamp(value, 0, 1);
                Apply("Set the room's outside light");
            }
        }
    }

    public double StoreyHeight
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            if (mode is null)
            {
                return 0;
            }

            return mode.Storey.Height;
        }
        set
        {
            ArchitectMode? mode = _viewport.Architect;
            if (mode is not null && !_refreshing)
            {
                mode.Storey.Height = (float)Math.Max(value, ArchitectMode.LowestWall);
                Apply("Set the storey's height");
            }
        }
    }

    public double PlanWallThickness
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            if (mode is null)
            {
                return 0;
            }

            return mode.Plan.Wall;
        }
        set
        {
            ArchitectMode? mode = _viewport.Architect;
            if (mode is not null && !_refreshing)
            {
                mode.Plan.Wall = (float)Math.Max(value, 0.02);
                Apply("Set the walls' thickness");
            }
        }
    }

    public double PlanFloor
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            if (mode is null)
            {
                return 0;
            }

            return mode.Plan.Floor;
        }
        set
        {
            ArchitectMode? mode = _viewport.Architect;
            if (mode is not null && !_refreshing)
            {
                mode.Plan.Floor = (float)Math.Max(value, 0);
                Apply("Set the floor's thickness");
            }
        }
    }

    public bool HasCeiling
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            return mode is not null && mode.Storey.Ceiling;
        }
        set
        {
            ArchitectMode? mode = _viewport.Architect;
            if (mode is not null && !_refreshing && mode.Storey.Ceiling != value)
            {
                mode.Storey.Ceiling = value;
                Apply(value ? "Add the ceiling" : "Take the ceiling out");
            }
        }
    }

    public bool ShowsNewOpening
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            return mode is not null && mode.Tool == ArchitectToolType.Opening;
        }
    }

    public double NewWidth
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            if (mode is null)
            {
                return 1;
            }

            return mode.NewWidth;
        }
        set
        {
            ArchitectMode? mode = _viewport.Architect;
            if (mode is not null)
            {
                mode.NewWidth = (float)Math.Max(value, 0.1);
            }
        }
    }

    public double NewHeight
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            if (mode is null)
            {
                return 2.1;
            }

            return mode.NewHeight;
        }
        set
        {
            ArchitectMode? mode = _viewport.Architect;
            if (mode is not null)
            {
                mode.NewHeight = (float)Math.Max(value, 0.1);
            }
        }
    }

    public int NewAnchorIndex
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            if (mode is null)
            {
                return 0;
            }

            return (int)mode.NewAnchor;
        }
        set
        {
            ArchitectMode? mode = _viewport.Architect;
            if (mode is not null && value >= 0 && value <= (int)OpeningAnchorType.Free)
            {
                mode.NewAnchor = (OpeningAnchorType)value;
                OnPropertyChanged(nameof(IsNewFree));
            }
        }
    }

    public bool IsNewFree
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            return mode is not null && mode.NewAnchor == OpeningAnchorType.Free;
        }
    }

    public double NewLift
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            if (mode is null)
            {
                return 0.9;
            }

            return mode.NewLift;
        }
        set
        {
            ArchitectMode? mode = _viewport.Architect;
            if (mode is not null)
            {
                mode.NewLift = (float)Math.Max(value, 0);
            }
        }
    }

    public bool ShowsFittings
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            return mode is not null && mode.Tool == ArchitectToolType.Fitting;
        }
    }

    /// <summary>The fitting the Fitting tool places, by its place in <see cref="FittingNames"/>.</summary>
    public int FittingIndex
    {
        get { return _fittingIndex; }
        set
        {
            if (value == _fittingIndex)
            {
                return;
            }

            _fittingIndex = value;
            ArchitectMode? mode = _viewport.Architect;
            if (mode is not null)
            {
                mode.Fitting = null;
                if (value >= 0 && value < _fittings.Count)
                {
                    mode.Fitting = _fittings[value];
                }
            }

            OnPropertyChanged(nameof(FittingIndex));
        }
    }

    public bool HasNoFittings
    {
        get { return _fittings.Count == 0; }
    }

    /// <summary>The part picked in the Parts list, which picks it in the building.</summary>
    public int PartIndex
    {
        get { return _partIndex; }
        set
        {
            if (value == _partIndex)
            {
                return;
            }

            _partIndex = value;
            ArchitectMode? mode = _viewport.Architect;
            if (mode is not null && !_refreshing && value >= 0 && value < Parts.Count)
            {
                ArchitectPart part = Parts[value];
                mode.Select(part.Type, part.Id);
            }

            OnPropertyChanged(nameof(PartIndex));
        }
    }

    [RelayCommand]
    public void ApplyDraw()
    {
        BuildingDrawMode? draw = GetDraw();
        if (draw is not null)
        {
            draw.Apply();
        }
    }

    [RelayCommand]
    public void CancelDraw()
    {
        BuildingDrawMode? draw = GetDraw();
        if (draw is not null)
        {
            draw.Cancel();
        }
    }

    /// <summary>Puts the tool in hand: the rail, the menu and the keys come here.</summary>
    public void Choose(ArchitectToolType tool)
    {
        ArchitectMode? mode = _viewport.Architect;
        if (mode is null)
        {
            return;
        }

        if (tool == ArchitectToolType.Fitting && mode.Fitting is null && _fittings.Count > 0)
        {
            FittingIndex = 0;
        }

        mode.Tool = tool;
    }

    /// <summary>The right-click menu inside a building or while drawing one: the tools, Delete and Done.</summary>
    public List<MenuChoice> GetMenu()
    {
        const string Tools = "Tools";
        const string Building = "Building";
        List<MenuChoice> choices = new List<MenuChoice>();
        BuildingDrawMode? draw = GetDraw();
        if (draw is not null)
        {
            choices.Add(new MenuChoice("Apply", ApplyDraw, Tools, null, "Enter"));
            choices.Add(new MenuChoice("Cancel", CancelDraw, Tools, null, "Esc"));
            return choices;
        }

        AddToolChoice(choices, "Select", ArchitectToolType.Select, Core.Architect.ArchitectTools.Select, Tools);
        AddToolChoice(choices, "Push wall", ArchitectToolType.PushWall, Core.Architect.ArchitectTools.PushWall, Tools);
        AddToolChoice(choices, "Move corner", ArchitectToolType.MoveCorner, Core.Architect.ArchitectTools.MoveCorner, Tools);
        AddToolChoice(choices, "Wall", ArchitectToolType.Wall, Core.Architect.ArchitectTools.Wall, Tools);
        AddToolChoice(choices, "Opening", ArchitectToolType.Opening, Core.Architect.ArchitectTools.Opening, Tools);
        AddToolChoice(choices, "Door or window", ArchitectToolType.Fitting, Core.Architect.ArchitectTools.Fitting, Tools);
        choices.Add(new MenuChoice("Delete", DeleteSelected, Building, null, GetGesture(ViewportBindings.Delete)));
        choices.Add(new MenuChoice("Done", _viewport.LeaveArchitect, Building, null, "Esc"));
        return choices;
    }

    /// <summary>Reads every number again from the building or the drawing, and the parts and fittings when a building is entered.</summary>
    public void Refresh()
    {
        _refreshing = true;
        try
        {
            ArchitectMode? mode = _viewport.Architect;
            if (mode is not null)
            {
                if (FittingNames.Count == 0 && _fittings.Count == 0)
                {
                    LoadFittings();
                }

                RefreshParts(mode);
            }
            else if (Parts.Count > 0)
            {
                Parts.Clear();
                _partIndex = -1;
            }

            OnPropertyChanged(string.Empty);
        }
        finally
        {
            _refreshing = false;
        }
    }

    private void SetDrawType(BuildingDrawType type)
    {
        _nextDrawType = type;
        BuildingDrawMode? draw = GetDraw();
        if (draw is not null && !draw.IsRaising)
        {
            draw.DrawType = type;
        }

        OnPropertyChanged(nameof(IsCorners));
        OnPropertyChanged(nameof(IsRectangle));
    }

    private void LoadFittings()
    {
        _fittings.Clear();
        FittingNames.Clear();
        List<FittingChoice> found = FittingCatalog.Find(_viewport.Scene.Game.Engine.Resources);
        for (int i = 0; i < found.Count; i++)
        {
            _fittings.Add(found[i]);
            string pack = found[i].Pack;
            string name = found[i].Name;
            if (pack.Length > 0)
            {
                name = name + " (" + pack + ")";
            }

            FittingNames.Add(name);
        }
    }

    private void RefreshParts(ArchitectMode mode)
    {
        PlanStorey storey = mode.Storey;
        List<ArchitectPart> wanted = new List<ArchitectPart>();
        wanted.Add(new ArchitectPart(PlanPartType.None, -1, mode.Building.Name, "Building", 0));
        for (int i = 0; i < storey.Rooms.Count; i++)
        {
            wanted.Add(new ArchitectPart(PlanPartType.Room, i, storey.Rooms[i].Name, "Room", 1));
        }

        for (int i = 0; i < storey.Walls.Count; i++)
        {
            PlanWall wall = storey.Walls[i];
            string kind = wall.Outside ? "Outside wall" : "Inside wall";
            wanted.Add(new ArchitectPart(PlanPartType.Wall, wall.Id, ArchitectMode.WallName(wall), kind, 1));
        }

        for (int i = 0; i < storey.Openings.Count; i++)
        {
            PlanOpening opening = storey.Openings[i];
            string kind = opening.Fitting.IsNone ? "Opening" : "Fitting";
            wanted.Add(new ArchitectPart(PlanPartType.Opening, opening.Id, mode.OpeningName(opening), kind, 2));
        }

        bool same = wanted.Count == Parts.Count;
        for (int i = 0; same && i < wanted.Count; i++)
        {
            same = wanted[i].Matches(Parts[i]);
        }

        if (!same)
        {
            Parts.Clear();
            for (int i = 0; i < wanted.Count; i++)
            {
                Parts.Add(wanted[i]);
            }
        }

        _partIndex = -1;
        for (int i = 0; i < Parts.Count; i++)
        {
            ArchitectPart part = Parts[i];
            bool isBuilding = part.Type == PlanPartType.None && mode.SelectedType == PlanPartType.None;
            if (isBuilding || (part.Type == mode.SelectedType && part.Id == mode.SelectedId && part.Type != PlanPartType.None))
            {
                _partIndex = i;
                break;
            }
        }
    }

    private void AddToolChoice(List<MenuChoice> choices, string name, ArchitectToolType tool, string binding, string group)
    {
        ToolChoice choice = new ToolChoice(this, tool);
        Action run = choice.Run;
        choices.Add(new MenuChoice(name, run, group, null, GetGesture(binding)));
    }

    private string? GetGesture(string id)
    {
        KeyBinding? binding = _viewport.Tools.Bindings.Get(id);
        if (binding is null)
        {
            return null;
        }

        return binding.Gesture;
    }

    private void DeleteSelected()
    {
        ArchitectMode? mode = _viewport.Architect;
        if (mode is not null)
        {
            mode.DeleteSelected();
        }
    }

    private void Apply(string name)
    {
        ArchitectMode? mode = _viewport.Architect;
        if (mode is not null)
        {
            mode.Apply(name);
        }
    }

    private double GetCorner(int index)
    {
        PlanOpening? opening = GetOpening();
        if (opening is null)
        {
            return 0;
        }

        return opening.Corners[index].Across;
    }

    private void SetCorner(int index, double value)
    {
        PlanOpening? opening = GetOpening();
        if (opening is null || _refreshing)
        {
            return;
        }

        float size = (float)Math.Clamp(value, 0, 1);
        SetCornerSize(opening, index, size);
        if (LinksTop && index < 2)
        {
            SetCornerSize(opening, 1 - index, size);
        }

        Apply("Set the opening's corners");
    }

    private static void SetCornerSize(PlanOpening opening, int index, float size)
    {
        OpeningCorner corner = opening.Corners[index];
        corner.Across = size;
        corner.Up = size;
        opening.Corners[index] = corner;
    }

    private BuildingDrawMode? GetDraw()
    {
        return _viewport.BuildingDraw;
    }

    private PlanWall? GetWall()
    {
        ArchitectMode? mode = _viewport.Architect;
        if (mode is null)
        {
            return null;
        }

        return mode.SelectedWall;
    }

    private PlanOpening? GetOpening()
    {
        ArchitectMode? mode = _viewport.Architect;
        if (mode is null)
        {
            return null;
        }

        return mode.SelectedOpening;
    }

    private PlanRoom? GetRoom()
    {
        ArchitectMode? mode = _viewport.Architect;
        if (mode is null)
        {
            return null;
        }

        return mode.SelectedRoom;
    }

    private static bool TryGetLine(ArchitectMode mode, PlanWall wall, out Vector2Pair line)
    {
        System.Numerics.Vector2 start;
        System.Numerics.Vector2 end;
        bool found = PlanGeometry.TryGetLine(mode.Storey, wall, out start, out end);
        line = new Vector2Pair(start, end);
        return found;
    }

    private static string Metres(float value)
    {
        return value.ToString("0.00", CultureInfo.InvariantCulture);
    }

    /// <summary>The two ends of a wall's line.</summary>
    private readonly struct Vector2Pair
    {
        public readonly System.Numerics.Vector2 Start;
        public readonly System.Numerics.Vector2 End;

        public Vector2Pair(System.Numerics.Vector2 start, System.Numerics.Vector2 end)
        {
            Start = start;
            End = end;
        }
    }

    /// <summary>A tool in the right-click menu: choosing it puts it in hand.</summary>
    private sealed class ToolChoice
    {
        private readonly ArchitectToolsViewModel _owner;
        private readonly ArchitectToolType _tool;

        public ToolChoice(ArchitectToolsViewModel owner, ArchitectToolType tool)
        {
            _owner = owner;
            _tool = tool;
        }

        public void Run()
        {
            _owner.Choose(_tool);
        }
    }
}
