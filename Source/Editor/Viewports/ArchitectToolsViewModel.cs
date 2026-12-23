using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;

using Avalonia.Media;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Architect;
using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Menus;
using Straylight.Extensions.Architect.Making;
using Straylight.Extensions.Architect.Plans;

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

    public ArchitectToolsViewModel(ViewportViewModel viewport)
    {
        _viewport = viewport;
        OutsideMaterial = new AssetPickerViewModel(FindMaterials, true, ChooseOutside);
        InsideMaterial = new AssetPickerViewModel(FindMaterials, true, ChooseInside);
        FloorMaterial = new AssetPickerViewModel(FindMaterials, true, ChooseFloor);
        TrimMaterial = new AssetPickerViewModel(FindMaterials, true, ChooseTrim);
    }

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

    internal ArchitectMode? Mode
    {
        get { return _viewport.Architect; }
    }

    public Geometry PartIcon
    {
        get
        {
            if (ShowsDoor)
            {
                return LucideIcons.Door;
            }

            if (ShowsWindowGlass)
            {
                return LucideIcons.Window;
            }

            if (ShowsOpening)
            {
                return LucideIcons.CutOpening;
            }

            if (ShowsWall)
            {
                return IsCurved ? LucideIcons.BendWall : LucideIcons.DrawWall;
            }

            if (ShowsPillar || ShowsNewPillar)
            {
                return LucideIcons.Pillar;
            }

            if (ShowsRoom)
            {
                return LucideIcons.Room;
            }

            if (ShowsStairsCards)
            {
                return LucideIcons.Steps;
            }

            if (ShowsElevatorCard)
            {
                return LucideIcons.Elevator;
            }

            if (ShowsHoleCard)
            {
                return LucideIcons.GroundHole;
            }

            if (ShowsRoofCard)
            {
                return LucideIcons.Roof;
            }

            if (IsStoreyTab && Mode is not null)
            {
                return LucideIcons.Layers;
            }

            return LucideIcons.Building;
        }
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

    /// <summary>The name of what the panel is about: the storey on its tab, else the part picked, or the building when none is.</summary>
    public string PartTitle
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            if (mode is null)
            {
                return "Building";
            }

            if (IsStoreyTab)
            {
                return mode.Plan.GetName(mode.StoreyIndex);
            }

            if (mode.EditsDraft)
            {
                FittingChoice? fitting = mode.Fitting;
                if (mode.Tool == ArchitectToolType.Fitting && fitting is not null)
                {
                    return "New " + fitting.Name;
                }

                return "New opening";
            }

            PlanWall? wall = mode.SelectedWall;
            int walls = mode.PickedWallIds.Count;
            if (wall is not null && walls > 1)
            {
                return walls.ToString(CultureInfo.InvariantCulture) + " walls";
            }

            if (wall is not null)
            {
                if (wall.IsArc)
                {
                    return "Curved wall " + wall.Id.ToString(CultureInfo.InvariantCulture);
                }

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

            PlanPillar? pillar = mode.EditedPillar;
            if (pillar is not null)
            {
                return ArchitectMode.PillarName(pillar);
            }

            PlanRoom? room = mode.SelectedRoom;
            if (room is not null)
            {
                return room.Name;
            }

            PlanStairs? stairs = mode.EditedStairs;
            if (stairs is not null)
            {
                return mode.SelectedStairs is null ? "New stairs" : StairsName(stairs);
            }

            if (mode.EditedElevator is not null)
            {
                return mode.SelectedElevator is null ? "New elevator" : ElevatorName(mode.EditedElevator);
            }

            if (mode.SelectedHole is not null)
            {
                return "Hole " + mode.SelectedId.ToString(CultureInfo.InvariantCulture);
            }

            if (mode.EditedRoof is not null)
            {
                return mode.SelectedRoof is null ? "New roof" : "Roof";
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

            if (IsStoreyTab)
            {
                return "Storey";
            }

            PlanOpening? opening = mode.EditedOpening;
            if (mode.EditsDraft && opening is not null)
            {
                return GetKindName(opening);
            }

            PlanWall? wall = mode.SelectedWall;
            if (wall is not null && mode.PickedWallIds.Count > 1)
            {
                return "Walls";
            }

            if (wall is not null)
            {
                return wall.Outside ? "Outside wall" : "Inside wall";
            }

            if (opening is not null)
            {
                return GetKindName(opening);
            }

            if (mode.SelectedCorner is not null)
            {
                return "Corner";
            }

            PlanPillar? pillar = mode.EditedPillar;
            if (pillar is not null)
            {
                return PillarDetail(pillar);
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

    /// <summary>Whether one wall is picked, whose length shows; several show their count in the title instead.</summary>
    public bool ShowsWallLength
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            return mode is not null && GetWall() is not null && mode.PickedWallIds.Count <= 1;
        }
    }

    public string WallLength
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            PlanWall? wall = GetWall();
            if (mode is null || wall is null)
            {
                return string.Empty;
            }

            float length = PlanEdits.GetLength(mode.Storey, wall);
            return Metres(length) + " m";
        }
    }

    /// <summary>The picked walls' own thickness, the building's for a wall with none; none (NaN) while picked walls differ.</summary>
    public double WallThickness
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            List<PlanWall> walls = GetPickedWalls();
            if (mode is null || walls.Count == 0)
            {
                return 0;
            }

            float thickness = mode.Plan.GetThickness(walls[0]);
            for (int i = 1; i < walls.Count; i++)
            {
                if (mode.Plan.GetThickness(walls[i]) != thickness)
                {
                    return double.NaN;
                }
            }

            return thickness;
        }
        set
        {
            List<PlanWall> walls = GetPickedWalls();
            if (walls.Count == 0 || _refreshing || double.IsNaN(value))
            {
                return;
            }

            for (int i = 0; i < walls.Count; i++)
            {
                walls[i].Thickness = (float)Math.Max(value, 0.02);
            }

            Apply("Set " + GetPickedWallsName() + " thickness");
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
            List<PlanWall> walls = GetPickedWalls();
            ArchitectMode? mode = _viewport.Architect;
            if (walls.Count == 0 || mode is null || _refreshing)
            {
                return;
            }

            bool changed = false;
            for (int i = 0; i < walls.Count; i++)
            {
                PlanWall wall = walls[i];
                if (value == (wall.Height <= 0))
                {
                    continue;
                }

                wall.Height = mode.Storey.Height / 2;
                if (value)
                {
                    wall.Height = 0;
                }

                changed = true;
            }

            if (changed)
            {
                Apply("Set " + GetPickedWallsName() + " height");
            }
        }
    }

    /// <summary>The picked walls' height; none (NaN) while picked walls differ.</summary>
    public double WallHeight
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            List<PlanWall> walls = GetPickedWalls();
            if (mode is null || walls.Count == 0)
            {
                return 0;
            }

            float height = BuildingPlan.GetHeight(mode.Storey, walls[0]);
            for (int i = 1; i < walls.Count; i++)
            {
                if (BuildingPlan.GetHeight(mode.Storey, walls[i]) != height)
                {
                    return double.NaN;
                }
            }

            return height;
        }
        set
        {
            List<PlanWall> walls = GetPickedWalls();
            if (walls.Count == 0 || _refreshing || double.IsNaN(value))
            {
                return;
            }

            for (int i = 0; i < walls.Count; i++)
            {
                walls[i].Height = (float)Math.Max(value, ArchitectMode.LowestWall);
            }

            Apply("Set " + GetPickedWallsName() + " height");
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
                ApplyOpening("Set the opening's width");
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
                ApplyOpening("Set the opening's height");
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
                ApplyOpening("Slide the opening");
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
                ApplyOpening("Set the opening's anchor");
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
                ApplyOpening("Set the opening's lift");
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

    [ObservableProperty]
    public partial bool LinksBottom { get; set; } = true;

    public string ProfileName
    {
        get
        {
            CornerProfileType profile = (CornerProfileType)ProfileIndex;
            return profile.ToString();
        }
    }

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
            if (opening is null || _refreshing || value < 0 || value > (int)CornerProfileType.Scooped)
            {
                return;
            }

            for (int i = 0; i < PlanOpening.CornerCount; i++)
            {
                OpeningCorner corner = opening.Corners[i];
                corner.Profile = (CornerProfileType)value;
                // Zero is a round arc even when the profile is pointed. Keep a fitting's own lancet amount.
                if (corner.Profile == CornerProfileType.Pointed && corner.Amount <= 0)
                {
                    corner.Amount = 1;
                }

                opening.Corners[i] = corner;
            }

            ApplyOpening("Set the opening's corners");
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

        // The mode of a building just entered has none in hand: the last one picked, or the first, so the tool places at the first click.
        if (tool == ArchitectToolType.Fitting && mode.Fitting is null && _fittings.Count > 0)
        {
            _fittingIndex = Math.Clamp(_fittingIndex, 0, _fittings.Count - 1);
            mode.Fitting = _fittings[_fittingIndex];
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
        AddToolChoice(choices, "Split wall", ArchitectToolType.SplitWall, Core.Architect.ArchitectTools.SplitWall, Tools);
        AddToolChoice(choices, "Arc", ArchitectToolType.Arc, Core.Architect.ArchitectTools.Arc, Tools);
        AddToolChoice(choices, "Wall", ArchitectToolType.Wall, Core.Architect.ArchitectTools.Wall, Tools);
        AddToolChoice(choices, "Room", ArchitectToolType.Room, Core.Architect.ArchitectTools.Room, Tools);
        AddToolChoice(choices, "Pillar", ArchitectToolType.Pillar, Core.Architect.ArchitectTools.Pillar, Tools);
        AddToolChoice(choices, "Opening", ArchitectToolType.Opening, Core.Architect.ArchitectTools.Opening, Tools);
        AddToolChoice(choices, "Door or window", ArchitectToolType.Fitting, Core.Architect.ArchitectTools.Fitting, Tools);
        AddToolChoice(choices, "Stairs", ArchitectToolType.Stairs, Core.Architect.ArchitectTools.Stairs, Tools);
        AddToolChoice(choices, "Elevator", ArchitectToolType.Elevator, Core.Architect.ArchitectTools.Elevator, Tools);
        AddToolChoice(choices, "Hole in the floor", ArchitectToolType.Hole, Core.Architect.ArchitectTools.Hole, Tools);
        AddToolChoice(choices, "Roof", ArchitectToolType.Roof, Core.Architect.ArchitectTools.Roof, Tools);
        choices.Add(new MenuChoice("Add a storey", AddStorey, Building, null, GetGesture(Core.Architect.ArchitectTools.AddStorey)));
        choices.Add(new MenuChoice("Delete", DeleteSelected, Building, null, GetGesture(ViewportBindings.Delete)));
        choices.Add(new MenuChoice("Leave", _viewport.LeaveTop, Building, null, _viewport.LeaveGesture));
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

                RefreshStoreys(mode);
                RefreshMaterials(mode);
                RefreshParts(mode);
                FollowMode(mode);
            }
            else if (Parts.Count > 0 && !_viewport.IsCreating)
            {
                ClearParts();
            }

            OnPropertyChanged(string.Empty);
            RemoveListedPartCommand.NotifyCanExecuteChanged();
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
            string kind = GetKindName(opening);
            wanted.Add(new ArchitectPart(PlanPartType.Opening, opening.Id, mode.OpeningName(opening), kind, 2));
        }

        for (int i = 0; i < storey.Pillars.Count; i++)
        {
            PlanPillar pillar = storey.Pillars[i];
            wanted.Add(new ArchitectPart(PlanPartType.Pillar, pillar.Id, ArchitectMode.PillarName(pillar), "Pillar", 1));
        }

        AddBetweenStoreys(mode, wanted);

        bool same = wanted.Count == Parts.Count;
        for (int i = 0; same && i < wanted.Count; i++)
        {
            same = wanted[i].Matches(Parts[i]);
        }

        if (!same)
        {
            Parts = wanted;
            FilterParts(true);
        }
    }

    private void AddToolChoice(List<MenuChoice> choices, string name, ArchitectToolType tool, string binding, string group)
    {
        ToolChoice choice = new ToolChoice(this, tool);
        Action run = choice.Run;
        choices.Add(new MenuChoice(name, run, group, null, GetGesture(binding)));
    }

    /// <summary>The Arc tool's key as bound, shown on its card.</summary>
    public string? ArcKey
    {
        get { return GetGesture(Core.Architect.ArchitectTools.Arc); }
    }

    /// <summary>The Pillar tool's key as bound, shown on its card.</summary>
    public string? PillarKey
    {
        get { return GetGesture(Core.Architect.ArchitectTools.Pillar); }
    }

    /// <summary>The Door or window tool's key as bound, shown on its card.</summary>
    public string? FittingKey
    {
        get { return GetGesture(Core.Architect.ArchitectTools.Fitting); }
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
        bool linked = index < 2 ? LinksTop : LinksBottom;
        if (linked)
        {
            SetCornerSize(opening, index ^ 1, size);
        }

        ApplyOpening("Set the opening's corners");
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

    // The picked walls still in the plan, in the order picked; none when no wall is picked.
    private List<PlanWall> GetPickedWalls()
    {
        List<PlanWall> walls = new List<PlanWall>();
        ArchitectMode? mode = _viewport.Architect;
        if (mode is null || mode.SelectedWall is null)
        {
            return walls;
        }

        IReadOnlyList<int> ids = mode.PickedWallIds;
        for (int i = 0; i < ids.Count; i++)
        {
            PlanWall? wall = mode.Storey.FindWall(ids[i]);
            if (wall is not null)
            {
                walls.Add(wall);
            }
        }

        return walls;
    }

    // The picked walls' owner in a step's name: "Wall 5's" or "3 walls'".
    private string GetPickedWallsName()
    {
        List<PlanWall> walls = GetPickedWalls();
        if (walls.Count == 1)
        {
            return ArchitectMode.WallName(walls[0]) + "'s";
        }

        return walls.Count.ToString(CultureInfo.InvariantCulture) + " walls'";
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

        return mode.EditedOpening;
    }

    // A change to the opening shown: one step of the plan for a placed one, none for the one the tool places next.
    private void ApplyOpening(string name)
    {
        ArchitectMode? mode = _viewport.Architect;
        if (mode is null)
        {
            return;
        }

        if (mode.EditsDraft)
        {
            mode.EditDraft();
            return;
        }

        mode.Apply(name);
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
        return value.ToString("0.###", CultureInfo.InvariantCulture);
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
