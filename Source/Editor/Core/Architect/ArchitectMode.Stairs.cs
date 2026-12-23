using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;

using Straylight.Editor.Core.Buildings;
using Straylight.Editor.Core.Overlays;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Architect.Making;
using Straylight.Extensions.Architect.Plans;

namespace Straylight.Editor.Core.Architect;

/// <content>What joins and covers the storeys: stairs drawn from their foot the way one climbs, holes in a floor, and roofs.</content>
public sealed partial class ArchitectMode
{
    public static readonly Vector4 CutColor = new Vector4(0.95f, 0.3f, 0.25f, 0.9f);

    private const float StairsReach = 12;
    private const float LeastHole = 0.3f;
    private static readonly Vector4 AboveColor = new Vector4(0.85f, 0.8f, 0.7f, 0.25f);

    private readonly StairsLayout _layout = new StairsLayout();
    private readonly List<Vector2[]> _layoutHole = new List<Vector2[]>();
    private PlanStairs _stairsDraft = new PlanStairs(0, 0, 0);
    private readonly RoofMaker _roofMaker = new RoofMaker();
    private readonly List<Vector2[]> _roofOutlines = new List<Vector2[]>();
    private readonly List<Vector2[]> _roofAbove = new List<Vector2[]>();
    private readonly List<string> _roofProblems = new List<string>();
    private readonly PlanRoof _roofDraft = new PlanRoof(0, 0);
    private Vector2 _stairsFoot;
    private float _stairsHeading;

    public PlanStairs? SelectedStairs
    {
        get
        {
            if (SelectedType != PlanPartType.Stairs)
            {
                return null;
            }

            return Storey.FindStairs(SelectedId);
        }
    }

    public PlanHole? SelectedHole
    {
        get
        {
            if (SelectedType != PlanPartType.Hole)
            {
                return null;
            }

            return Storey.FindHole(SelectedId);
        }
    }

    public PlanRoof? SelectedRoof
    {
        get
        {
            if (SelectedType != PlanPartType.Roof)
            {
                return null;
            }

            return _plan.FindRoof(SelectedId);
        }
    }

    /// <summary>The stairs the panel edits: those picked, else the next the Stairs tool draws; null without either.</summary>
    public PlanStairs? EditedStairs
    {
        get
        {
            PlanStairs? stairs = SelectedStairs;
            if (stairs is null && _tool == ArchitectToolType.Stairs)
            {
                stairs = _stairsDraft;
            }

            return stairs;
        }
    }

    /// <summary>The roof the panel edits: the one picked, else the next the Roof tool puts on; null without either.</summary>
    public PlanRoof? EditedRoof
    {
        get
        {
            PlanRoof? roof = SelectedRoof;
            if (roof is null && _tool == ArchitectToolType.Roof)
            {
                roof = _roofDraft;
            }

            return roof;
        }
    }

    private bool IsStairsDrag
    {
        get { return _drag == ArchitectDragType.DrawStairs || _drag == ArchitectDragType.MoveStairs || _drag == ArchitectDragType.TurnStairs; }
    }

    /// <summary>Applies a change made to <see cref="EditedStairs"/>, which the next stairs drawn take too.</summary>
    public void ApplyStairs(string name)
    {
        PlanStairs? stairs = SelectedStairs;
        if (stairs is null)
        {
            Changed?.Invoke();
            return;
        }

        _stairsDraft = stairs.Copy();
        Apply(name);
    }

    /// <summary>Applies a change made to <see cref="EditedRoof"/>.</summary>
    public void ApplyRoof(string name)
    {
        PlanRoof? roof = SelectedRoof;
        if (roof is null)
        {
            Changed?.Invoke();
            return;
        }

        _roofDraft.Kind = roof.Kind;
        Apply(name);
    }

    /// <summary>The next form of the stairs or the roof in hand; false when neither is.</summary>
    public bool TakeNextKind()
    {
        PlanStairs? stairs = EditedStairs;
        if (stairs is not null && !IsDragging)
        {
            stairs.Kind = (StairsKindType)(((int)stairs.Kind + 1) % 4);
            ApplyStairs("Change the stairs' form");
            return true;
        }

        PlanElevator? elevator = EditedElevator;
        if (elevator is not null && !IsDragging)
        {
            elevator.Platform = !elevator.Platform;
            ApplyElevator("Change the elevator's form");
            return true;
        }

        PlanRoof? roof = EditedRoof;
        if (roof is not null)
        {
            roof.Kind = (RoofKindType)(((int)roof.Kind + 1) % 4);
            ApplyRoof("Change the roof's form");
            return true;
        }

        return false;
    }

    /// <summary>Turns the stairs in hand the other way round, or the picked elevator's door; false with neither.</summary>
    public bool FlipTurn()
    {
        PlanElevator? elevator = SelectedElevator;
        if (elevator is not null && !IsDragging)
        {
            elevator.Heading = (elevator.Heading + 180) % 360;
            ApplyElevator("Turn the elevator's door round");
            return true;
        }

        PlanStairs? stairs = EditedStairs;
        if (stairs is null || IsDragging)
        {
            return false;
        }

        stairs.TurnsRight = !stairs.TurnsRight;
        ApplyStairs("Turn the stairs the other way");
        return true;
    }

    /// <summary>The steps of the stairs as they are made, or why they cannot be; empty when nothing stands over their storey.</summary>
    public string DescribeStairs(PlanStairs stairs)
    {
        if (StoreyIndex + 1 >= _plan.Storeys.Count)
        {
            return "Add a storey above first";
        }

        if (!Lay(stairs))
        {
            return _layout.Problem;
        }

        string count = _layout.Steps.ToString(CultureInfo.InvariantCulture);
        string rise = _layout.Rise.ToString("0.000", CultureInfo.InvariantCulture);
        return count + " steps of " + rise + " m";
    }

    private bool Lay(PlanStairs stairs)
    {
        int above = StoreyIndex + 1;
        if (above >= _plan.Storeys.Count)
        {
            return false;
        }

        float climb = _plan.Storeys[above].Level - Storey.Level;
        return _layout.Lay(stairs, climb, _plan.Floor);
    }

    // The stairs, or the hole, the ray meets before what was picked.
    private void PickBetweenStoreys(in Ray ray, ref PlanPick pick)
    {
        PlanStorey storey = Storey;
        float nearest = float.MaxValue;
        if (!pick.IsNone)
        {
            nearest = pick.Distance;
        }

        for (int i = 0; i < storey.Stairs.Count; i++)
        {
            if (!Lay(storey.Stairs[i]))
            {
                continue;
            }

            for (int t = 0; t < _layout.TreadCount; t++)
            {
                Vector3 point;
                float height = storey.Level + _layout.GetTop(t);
                if (!PlanPicker.TryGetFloorPoint(in ray, height, out point))
                {
                    continue;
                }

                Vector2 at = new Vector2(point.X, point.Z);
                float distance = Vector3.Distance(ray.Origin, point);
                if (distance < nearest && PlanGeometry.Contains(_layout.GetTread(t), at))
                {
                    nearest = distance;
                    pick.Type = PlanPartType.Stairs;
                    pick.Id = storey.Stairs[i].Id;
                    pick.Point = point;
                    pick.Distance = distance;
                }
            }
        }

        if (pick.Type != PlanPartType.None && pick.Type != PlanPartType.Room)
        {
            return;
        }

        Vector3 floor;
        if (!PlanPicker.TryGetFloorPoint(in ray, storey.Level, out floor))
        {
            return;
        }

        Vector2 on = new Vector2(floor.X, floor.Z);
        PlanElevator? elevator = FindElevatorAt(in ray);
        if (elevator is not null)
        {
            pick.Type = PlanPartType.Elevator;
            pick.Id = elevator.Id;
            pick.Point = floor;
            return;
        }

        for (int i = 0; i < storey.Holes.Count; i++)
        {
            if (PlanGeometry.Contains(storey.Holes[i].Points, on))
            {
                pick.Type = PlanPartType.Hole;
                pick.Id = storey.Holes[i].Id;
                pick.Point = floor;
            }
        }
    }

    // The Stairs tool turns or moves the stairs under the mouse, else draws new ones from there the way the mouse goes.
    private void PressStairs(Vector2 pixel, Ray ray)
    {
        if (TakeStairsHandle(pixel, ray))
        {
            return;
        }

        PlanPick pick = PlanPicker.Pick(_plan, Storey, in ray);
        PickBetweenStoreys(in ray, ref pick);
        if (pick.Type == PlanPartType.Stairs)
        {
            Select(PlanPartType.Stairs, pick.Id);
            BeginStairsDrag(Storey.FindStairs(pick.Id)!, pixel, ray);
            return;
        }

        if (StoreyIndex + 1 >= _plan.Storeys.Count)
        {
            Reported?.Invoke("Add a storey above first (Ctrl+PgUp).");
            return;
        }

        Vector3 floor;
        if (!PlanPicker.TryGetFloorPoint(in ray, Storey.Level, out floor))
        {
            return;
        }

        _stairsFoot = Snap(new Vector2(floor.X, floor.Z));
        Vector3 ahead = Vector3.TransformNormal(_camera.Forward, _toLocal);
        _stairsHeading = RoundHeading(new Vector2(ahead.X, ahead.Z), 90);
        BeginDrag(ArchitectDragType.DrawStairs, "Draw stairs", pixel, ray, Storey.Level);
        DragStairs(Storey, true, floor);
        _dragMoved = true;
        Write();
        Changed?.Invoke();
        Reported?.Invoke("Stairs: drag the way one climbs. Tab changes the form, F the turn.");
    }

    private bool TakeStairsHandle(Vector2 pixel, Ray ray)
    {
        PlanStairs? stairs = SelectedStairs;
        if (stairs is null)
        {
            return false;
        }

        Vector2 head = _camera.Project(GetStairsHead(stairs), _width, _height);
        if (Vector2.Distance(head, pixel) > StairsReach)
        {
            return false;
        }

        BeginDrag(ArchitectDragType.TurnStairs, "Turn the stairs", pixel, ray, Storey.Level);
        return true;
    }

    private void BeginStairsDrag(PlanStairs stairs, Vector2 pixel, Ray ray)
    {
        Vector3 floor;
        PlanPicker.TryGetFloorPoint(in ray, Storey.Level, out floor);
        _grab = new Vector2(stairs.X - floor.X, stairs.Z - floor.Z);
        BeginDrag(ArchitectDragType.MoveStairs, "Move the stairs", pixel, ray, Storey.Level);
    }

    private bool DragStairs(PlanStorey storey, bool onFloor, Vector3 floor)
    {
        if (!onFloor)
        {
            return false;
        }

        Vector2 point = new Vector2(floor.X, floor.Z);
        if (_drag == ArchitectDragType.DrawStairs)
        {
            PlanStairs drawn = _stairsDraft.Copy();
            drawn.Id = PlanEdits.NextId(storey);
            drawn.X = _stairsFoot.X;
            drawn.Z = _stairsFoot.Y;
            Vector2 way = point - _stairsFoot;
            if (way.Length() > 0.4f)
            {
                _stairsHeading = RoundHeading(way, GetHeadingStep());
            }

            drawn.Heading = _stairsHeading;
            storey.Stairs.Add(drawn);
            SelectedType = PlanPartType.Stairs;
            SelectedId = drawn.Id;
            return true;
        }

        PlanStairs? stairs = storey.FindStairs(SelectedId);
        if (stairs is null)
        {
            return false;
        }

        if (_drag == ArchitectDragType.TurnStairs)
        {
            Vector2 foot = new Vector2(stairs.X, stairs.Z);
            stairs.Heading = RoundHeading(point - foot, GetHeadingStep());
            return true;
        }

        Vector2 at = Snap(point + _grab);
        stairs.X = at.X;
        stairs.Z = at.Y;
        return true;
    }

    private float GetHeadingStep()
    {
        if (_snap.IsOn)
        {
            return 15;
        }

        return 1;
    }

    private static float RoundHeading(Vector2 way, float step)
    {
        float degrees = MathF.Atan2(way.X, way.Y) * 180 / MathF.PI;
        float rounded = MathF.Round(degrees / step) * step;
        if (rounded < 0)
        {
            rounded += 360;
        }

        return rounded % 360;
    }

    private void PressHole(Vector2 pixel, Ray ray)
    {
        if (StoreyIndex == 0)
        {
            Reported?.Invoke("The lowest floor has nothing under it.");
            return;
        }

        Vector3 floor;
        if (!PlanPicker.TryGetFloorPoint(in ray, Storey.Level, out floor))
        {
            return;
        }

        _roomStart = Snap(new Vector2(floor.X, floor.Z));
        _roomEnd = _roomStart;
        Select(PlanPartType.None, -1);
        BeginDrag(ArchitectDragType.Hole, "Cut a hole", pixel, ray, Storey.Level);
    }

    private void ReleaseHole()
    {
        _drag = ArchitectDragType.None;
        Vector2 low = Vector2.Min(_roomStart, _roomEnd);
        Vector2 high = Vector2.Max(_roomStart, _roomEnd);
        if (high.X - low.X < LeastHole || high.Y - low.Y < LeastHole)
        {
            History.CancelGroup();
            Reported?.Invoke("Hole: drag from one corner to the other.");
            Changed?.Invoke();
            return;
        }

        PlanHole hole = new PlanHole(PlanEdits.NextId(Storey));
        hole.Points = new Vector2[] { low, new Vector2(high.X, low.Y), high, new Vector2(low.X, high.Y) };
        Storey.Holes.Add(hole);
        Write();
        History.EndGroup();
        Select(PlanPartType.Hole, hole.Id);
        Reported?.Invoke("Cut a hole in the floor.");
    }

    // A click puts the roof on the storey, or on the first over it that none covers; one that has a roof has it picked.
    private void PressRoof()
    {
        int index = StoreyIndex;
        while (PlanStoreys.IsCovered(_plan, index))
        {
            index++;
        }

        int storey = _plan.Storeys[index].Id;
        PlanRoof? roof = PlanStoreys.FindRoofOver(_plan, storey);
        if (roof is null)
        {
            roof = new PlanRoof(PlanStoreys.NextRoofId(_plan), storey);
            roof.Kind = _roofDraft.Kind;
            roof.Pitch = _roofDraft.Pitch;
            roof.Overhang = _roofDraft.Overhang;
            roof.Thickness = _roofDraft.Thickness;
            roof.Parapet = _roofDraft.Parapet;
            _plan.Roofs.Add(roof);
            WriteStep("Put a roof on");
            Reported?.Invoke("Put a roof on " + _plan.GetName(index) + ". Tab changes its form.");
        }

        Select(PlanPartType.Roof, roof.Id);
    }

    private bool RemoveBetweenStoreys(out string name)
    {
        name = string.Empty;
        PlanStairs? stairs = SelectedStairs;
        PlanHole? hole = SelectedHole;
        PlanRoof? roof = SelectedRoof;
        if (stairs is not null)
        {
            name = "Delete the stairs";
            History.BeginGroup(name);
            Storey.Stairs.Remove(stairs);
        }
        else if (hole is not null)
        {
            name = "Fill the hole";
            History.BeginGroup(name);
            Storey.Holes.Remove(hole);
        }
        else if (RemoveElevator(out name))
        {
            return true;
        }
        else if (roof is not null)
        {
            name = "Take the roof off";
            History.BeginGroup(name);
            _plan.Roofs.Remove(roof);
        }

        return name.Length > 0;
    }

    // The end of the arrow from the foot, which turns the stairs.
    private Vector3 GetStairsHead(PlanStairs stairs)
    {
        float turn = stairs.Heading * MathF.PI / 180;
        float reach = 1.2f;
        if (stairs.Kind == StairsKindType.Spiral)
        {
            reach = StairsLayout.Pole + stairs.Width + 0.4f;
        }

        return ToWorld(new Vector3(stairs.X + (MathF.Sin(turn) * reach), Storey.Level + 0.02f, stairs.Z + (MathF.Cos(turn) * reach)));
    }

    private void DrawBetweenStoreys(OverlayBuilder overlay, PlanStorey storey)
    {
        bool joins = _tool == ArchitectToolType.Stairs || _tool == ArchitectToolType.Elevator || _tool == ArchitectToolType.Hole;
        if (joins && StoreyIndex + 1 < _plan.Storeys.Count)
        {
            PlanStorey above = _plan.Storeys[StoreyIndex + 1];
            for (int i = 0; i < above.Walls.Count; i++)
            {
                DrawWall(overlay, above, above.Walls[i], AboveColor, 1, false);
            }
        }

        for (int i = 0; i < storey.Holes.Count; i++)
        {
            PlanHole hole = storey.Holes[i];
            Vector4 color = CutColor;
            float width = 1.5f;
            if (SelectedType == PlanPartType.Hole && SelectedId == hole.Id)
            {
                color = SelectedColor;
                width = 2.5f;
            }

            DrawLoop(overlay, hole.Points, storey.Level + 0.01f, color, width, false);
        }

        for (int i = 0; i < storey.Stairs.Count; i++)
        {
            DrawStairs(overlay, storey, storey.Stairs[i]);
        }

        DrawElevators(overlay);
        DrawRoofs(overlay);
        if (_drag == ArchitectDragType.Hole)
        {
            Vector2 low = Vector2.Min(_roomStart, _roomEnd);
            Vector2 high = Vector2.Max(_roomStart, _roomEnd);
            Vector2[] loop = new Vector2[] { low, new Vector2(high.X, low.Y), high, new Vector2(low.X, high.Y) };
            DrawLoop(overlay, loop, storey.Level + 0.01f, CutColor, 2, true);
        }
        else if ((_tool == ArchitectToolType.Stairs || _tool == ArchitectToolType.Elevator) && _drag == ArchitectDragType.None && _hasHoverFloor && _hover.Type != PlanPartType.Stairs && _hover.Type != PlanPartType.Elevator)
        {
            Vector3 hover = ToWorld(new Vector3(_hoverFloor.X, storey.Level, _hoverFloor.Y));
            overlay.AddDot(hover, 4, PreviewColor);
        }
    }

    // The eaves, hips and ridges of the roofs, while one is picked or the tool is in hand.
    private void DrawRoofs(OverlayBuilder overlay)
    {
        if (_tool != ArchitectToolType.Roof && SelectedType != PlanPartType.Roof)
        {
            return;
        }

        for (int i = 0; i < _plan.Roofs.Count; i++)
        {
            PlanRoof roof = _plan.Roofs[i];
            int storey = _plan.IndexOf(roof.Storey);
            if (storey < 0 || roof.Over.Length > 0)
            {
                continue;
            }

            Vector4 color = WallColor;
            float width = 1.5f;
            if (SelectedType == PlanPartType.Roof && SelectedId == roof.Id)
            {
                color = SelectedColor;
                width = 2.5f;
            }

            PlanStoreys.FindOutlines(_plan, storey, _roofOutlines);
            PlanStoreys.FindOutlines(_plan, storey + 1, _roofAbove);
            _roofProblems.Clear();
            _roofMaker.Make(_plan, _plan.Storeys[storey], roof, _roofOutlines, _roofAbove, "roof", _roofProblems);
            for (int e = 1; e < _roofMaker.Lines.Count; e += 2)
            {
                Vector3 from = ToWorld(_roofMaker.Lines[e - 1]);
                Vector3 to = ToWorld(_roofMaker.Lines[e]);
                overlay.AddLine(from, to, color, width);
            }
        }
    }

    private void DrawStairs(OverlayBuilder overlay, PlanStorey storey, PlanStairs stairs)
    {
        bool isPicked = SelectedType == PlanPartType.Stairs && SelectedId == stairs.Id;
        bool isHovered = _hover.Type == PlanPartType.Stairs && _hover.Id == stairs.Id;
        if (!Lay(stairs))
        {
            Vector3 foot = ToWorld(new Vector3(stairs.X, storey.Level, stairs.Z));
            overlay.AddHandle(foot, 6, CutColor, CutColor);
            return;
        }

        Vector4 color = WallColor;
        float width = 1;
        if (isPicked)
        {
            color = SelectedColor;
            width = 2;
        }
        else if (isHovered)
        {
            color = HoverColor;
            width = 2;
        }

        for (int t = 0; t < _layout.TreadCount; t++)
        {
            DrawLoop(overlay, _layout.GetTread(t), storey.Level + _layout.GetTop(t), color, width, false);
        }

        if (!isPicked)
        {
            return;
        }

        // The hole in the floor above, and the walls the stairs run through.
        _layoutHole.Clear();
        _layout.GetHole(_layoutHole);
        float over = storey.Level + _layout.Climb;
        for (int i = 0; i < _layoutHole.Count; i++)
        {
            DrawLoop(overlay, _layoutHole[i], over, CutColor, 1.5f, true);
        }

        for (int i = 0; i < storey.Walls.Count; i++)
        {
            Vector2 start;
            Vector2 end;
            if (!PlanGeometry.TryGetLine(storey, storey.Walls[i], out start, out end))
            {
                continue;
            }

            float inside = 0;
            for (int t = 0; t < _layout.TreadCount; t++)
            {
                inside += PlanGeometry.GetInside(_layout.GetTread(t), start, end);
            }

            if (inside > 0.05f)
            {
                DrawWall(overlay, storey, storey.Walls[i], CutColor, 2.5f, true);
            }
        }

        Vector3 from = ToWorld(new Vector3(stairs.X, storey.Level + 0.02f, stairs.Z));
        Vector3 head = GetStairsHead(stairs);
        Vector3 tip = head + ((head - from) * 0.2f);
        overlay.AddLine(from, head, HandleColor, 3);
        overlay.AddCone(head, tip, 7, HandleColor);
        overlay.AddHandle(from, 5, Vector4.One, HandleColor);
        overlay.AddHandle(head, 5, HandleColor, HandleColor);
    }

    private void DrawLoop(OverlayBuilder overlay, ReadOnlySpan<Vector2> loop, float height, Vector4 color, float width, bool dashed)
    {
        for (int i = 0; i < loop.Length; i++)
        {
            Vector2 start = loop[i];
            Vector2 end = loop[(i + 1) % loop.Length];
            Vector3 from = ToWorld(new Vector3(start.X, height, start.Y));
            Vector3 to = ToWorld(new Vector3(end.X, height, end.Y));
            if (dashed)
            {
                overlay.AddDashedLine(from, to, color, width);
            }
            else
            {
                overlay.AddLine(from, to, color, width);
            }
        }
    }

    private void LabelBetweenStoreys(List<ArchitectLabel> labels, PlanStorey storey)
    {
        LabelElevator(labels);
        PlanStairs? stairs = SelectedStairs;
        if (stairs is null)
        {
            return;
        }

        string steps = DescribeStairs(stairs);
        PlanLabelKind kind = PlanLabelKind.Dimension;
        if (IsStairsDrag)
        {
            kind = PlanLabelKind.Drag;
        }

        if (!Lay(stairs))
        {
            Vector3 foot = ToWorld(new Vector3(stairs.X, storey.Level + 0.5f, stairs.Z));
            labels.Add(new ArchitectLabel(foot, "Stairs", steps, PlanLabelKind.Cut));
            return;
        }

        Vector2 top = (_layout.ArrivalFrom + _layout.ArrivalTo) / 2;
        Vector3 at = ToWorld(new Vector3(top.X, storey.Level + _layout.Climb, top.Y));
        labels.Add(new ArchitectLabel(at, steps, "up to " + _plan.GetName(StoreyIndex + 1), kind));
    }
}
