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

/// <content>Elevators: a shaft stood through the storeys with a click, its door turned by dragging, picked and moved on any storey it passes.</content>
public sealed partial class ArchitectMode
{
    private readonly PlanElevator _elevatorDraft = new PlanElevator(0, 0, 0);
    private Vector2 _elevatorPlace;
    private float _elevatorHeading;

    public PlanElevator? SelectedElevator
    {
        get
        {
            if (SelectedType != PlanPartType.Elevator)
            {
                return null;
            }

            return _plan.FindElevator(SelectedId);
        }
    }

    /// <summary>The elevator the panel edits: the one picked, else the next the Elevator tool stands; null without either.</summary>
    public PlanElevator? EditedElevator
    {
        get
        {
            PlanElevator? elevator = SelectedElevator;
            if (elevator is null && _tool == ArchitectToolType.Elevator)
            {
                elevator = _elevatorDraft;
            }

            return elevator;
        }
    }

    private bool IsElevatorDrag
    {
        get { return _drag == ArchitectDragType.DrawElevator || _drag == ArchitectDragType.MoveElevator || _drag == ArchitectDragType.TurnElevator; }
    }

    /// <summary>Applies a change made to <see cref="EditedElevator"/>, whose form the next one stood takes too.</summary>
    public void ApplyElevator(string name)
    {
        PlanElevator? elevator = SelectedElevator;
        if (elevator is null)
        {
            Changed?.Invoke();
            return;
        }

        CopyForm(elevator, _elevatorDraft);
        Apply(name);
    }

    /// <summary>Whether a picked elevator stops at the storey.</summary>
    public bool StopsAt(PlanElevator elevator, int index)
    {
        int storey = _plan.Storeys[index].Id;
        return index >= _plan.IndexOf(elevator.From) && index <= _plan.IndexOf(elevator.To) && !elevator.Skips.Contains(storey);
    }

    /// <summary>Makes the picked elevator stop at a storey or pass it; its lowest and highest stop follow, and it keeps two.</summary>
    public void SetStop(int index, bool stops)
    {
        PlanElevator? elevator = SelectedElevator;
        if (elevator is null || StopsAt(elevator, index) == stops)
        {
            return;
        }

        List<int> stopped = new List<int>();
        for (int i = 0; i < _plan.Storeys.Count; i++)
        {
            bool there = StopsAt(elevator, i);
            if (i == index)
            {
                there = stops;
            }

            if (there)
            {
                stopped.Add(i);
            }
        }

        if (stopped.Count < 2)
        {
            Reported?.Invoke("An elevator needs two stops.");
            Changed?.Invoke();
            return;
        }

        PlanStoreys.SetStops(_plan, elevator, stopped);
        ApplyElevator("Change where the elevator stops");
    }

    /// <summary>From where to where the elevator goes, and its stops.</summary>
    public string DescribeElevator(PlanElevator elevator)
    {
        if (_plan.Storeys.Count < 2)
        {
            return "Add a storey above first";
        }

        if (elevator == _elevatorDraft)
        {
            return _plan.GetName(0) + " to " + _plan.GetName(_plan.Storeys.Count - 1);
        }

        int stops = 0;
        for (int i = 0; i < _plan.Storeys.Count; i++)
        {
            if (StopsAt(elevator, i))
            {
                stops++;
            }
        }

        int from = _plan.IndexOf(elevator.From);
        int to = _plan.IndexOf(elevator.To);
        if (from < 0 || to < 0)
        {
            return "A stop of it is gone";
        }

        string count = stops.ToString(CultureInfo.InvariantCulture);
        return _plan.GetName(from) + " to " + _plan.GetName(to) + ", " + count + " stops";
    }

    private static void CopyForm(PlanElevator from, PlanElevator to)
    {
        to.Platform = from.Platform;
        to.Width = from.Width;
        to.Depth = from.Depth;
        to.Speed = from.Speed;
    }

    // The elevator whose shaft the ray meets first on the storey, nearer than the distance.
    private PlanElevator? FindElevatorAt(in Ray ray, ref float nearest)
    {
        PlanElevator? found = null;
        for (int i = 0; i < _plan.Elevators.Count; i++)
        {
            PlanElevator elevator = _plan.Elevators[i];
            float distance;
            if (Passes(elevator, StoreyIndex) && MeetsShaft(in ray, elevator, out distance) && distance < nearest)
            {
                nearest = distance;
                found = elevator;
            }
        }

        return found;
    }

    // Where the ray enters the shaft's stretch of the storey, a box in the shaft's own space.
    private bool MeetsShaft(in Ray ray, PlanElevator elevator, out float distance)
    {
        float turn = -elevator.Heading / Degrees;
        Quaternion back = Quaternion.CreateFromAxisAngle(Vector3.UnitY, turn);
        Vector3 stands = new Vector3(elevator.X, Storey.Level, elevator.Z);
        Vector3 origin = Vector3.Transform(ray.Origin - stands, back);
        Vector3 way = Vector3.Transform(ray.Direction, back);
        Vector3 min = new Vector3((-elevator.Width / 2) - ShaftMaker.Wall, 0, (-elevator.Depth / 2) - ShaftMaker.Wall);
        Vector3 max = new Vector3(-min.X, Storey.Height, -min.Z);
        float enters = 0;
        float leaves = float.MaxValue;
        distance = 0;
        for (int axis = 0; axis < 3; axis++)
        {
            if (MathF.Abs(way[axis]) < 1e-6f)
            {
                if (origin[axis] < min[axis] || origin[axis] > max[axis])
                {
                    return false;
                }

                continue;
            }

            float first = (min[axis] - origin[axis]) / way[axis];
            float second = (max[axis] - origin[axis]) / way[axis];
            float near = MathF.Min(first, second);
            float far = MathF.Max(first, second);
            enters = MathF.Max(enters, near);
            leaves = MathF.Min(leaves, far);
        }

        distance = enters;
        return enters <= leaves;
    }

    private bool Passes(PlanElevator elevator, int index)
    {
        return index >= _plan.IndexOf(elevator.From) && index <= _plan.IndexOf(elevator.To);
    }

    // The Elevator tool turns or moves the one under the mouse, else stands a new one there through every storey, its door to the camera.
    private void PressElevator(Vector2 pixel, Ray ray)
    {
        if (TakeElevatorHandle(pixel, ray))
        {
            return;
        }

        float nearest = float.MaxValue;
        PlanElevator? there = FindElevatorAt(in ray, ref nearest);
        if (there is not null)
        {
            Vector3 met = ray.Origin + (ray.Direction * nearest);
            BeginElevatorDrag(there, pixel, ray, met.Y);
            return;
        }

        if (_plan.Storeys.Count < 2)
        {
            Reported?.Invoke("Add a storey above first (Ctrl+PgUp): an elevator needs two.");
            return;
        }

        Vector3 floor;
        if (_plan.Elevators.Count == PlanPieceJson.MostElevators || !PlanPicker.TryGetFloorPoint(in ray, Storey.Level, out floor))
        {
            return;
        }

        _elevatorPlace = Snap(new Vector2(floor.X, floor.Z));
        Vector3 ahead = Vector3.TransformNormal(_camera.Forward, _toLocal);
        _elevatorHeading = RoundHeading(new Vector2(-ahead.X, -ahead.Z), 90);
        BeginDrag(ArchitectDragType.DrawElevator, "Stand an elevator", pixel, ray, Storey.Level);
        DragElevator(_plan, true, floor);
        _dragMoved = true;
        Write();
        Changed?.Invoke();
        Reported?.Invoke("Elevator: drag to where one steps in from. Tab changes its form, F turns its door round.");
    }

    private bool TakeElevatorHandle(Vector2 pixel, Ray ray)
    {
        PlanElevator? elevator = SelectedElevator;
        if (elevator is null)
        {
            return false;
        }

        Vector2 head = _camera.Project(GetElevatorHead(elevator), _width, _height);
        if (Vector2.Distance(head, pixel) > StairsReach)
        {
            return false;
        }

        BeginDrag(ArchitectDragType.TurnElevator, "Turn the elevator's door", pixel, ray, Storey.Level);
        return true;
    }

    // It moves at the height it was taken at, so it stays under the mouse.
    private void BeginElevatorDrag(PlanElevator elevator, Vector2 pixel, Ray ray, float height)
    {
        Select(PlanPartType.Elevator, elevator.Id);
        Vector3 floor;
        PlanPicker.TryGetFloorPoint(in ray, height, out floor);
        _grab = new Vector2(elevator.X - floor.X, elevator.Z - floor.Z);
        BeginDrag(ArchitectDragType.MoveElevator, "Move the elevator", pixel, ray, height);
    }

    // Each move starts again from the plan before the drag, so one being drawn is stood in it anew.
    private bool DragElevator(BuildingPlan plan, bool onFloor, Vector3 floor)
    {
        if (!onFloor)
        {
            return false;
        }

        Vector2 point = new Vector2(floor.X, floor.Z);
        if (_drag == ArchitectDragType.DrawElevator)
        {
            Vector2 aside = point - _elevatorPlace;
            if (aside.Length() > 0.4f)
            {
                _elevatorHeading = RoundHeading(aside, 90);
            }

            int id = PlanStoreys.NextElevatorId(plan);
            PlanElevator made = new PlanElevator(id, _elevatorPlace.X, _elevatorPlace.Y);
            CopyForm(_elevatorDraft, made);
            made.Heading = _elevatorHeading;
            made.From = plan.Storeys[0].Id;
            made.To = plan.Storeys[plan.Storeys.Count - 1].Id;
            made.Rests = made.From;
            plan.Elevators.Add(made);
            SelectedType = PlanPartType.Elevator;
            SelectedId = made.Id;
            return true;
        }

        PlanElevator? elevator = plan.FindElevator(SelectedId);
        if (elevator is null)
        {
            return false;
        }

        if (_drag == ArchitectDragType.MoveElevator)
        {
            Vector2 at = Snap(point + _grab);
            elevator.X = at.X;
            elevator.Z = at.Y;
            return true;
        }

        Vector2 way = point - new Vector2(elevator.X, elevator.Z);
        elevator.Heading = RoundHeading(way, 90);
        return true;
    }

    private bool RemoveElevator(out string name)
    {
        name = string.Empty;
        PlanElevator? elevator = SelectedElevator;
        if (elevator is null)
        {
            return false;
        }

        name = "Take the elevator out";
        History.BeginGroup(name);
        _plan.Elevators.Remove(elevator);
        return true;
    }

    private Vector3 GetElevatorHead(PlanElevator elevator)
    {
        Vector2 head = ShaftMaker.ToPlan(elevator, 0, (elevator.Depth / 2) + 1);
        return ToWorld(new Vector3(head.X, Storey.Level + 0.02f, head.Y));
    }

    private void DrawElevators(OverlayBuilder overlay)
    {
        for (int i = 0; i < _plan.Elevators.Count; i++)
        {
            PlanElevator elevator = _plan.Elevators[i];
            bool isPicked = SelectedType == PlanPartType.Elevator && SelectedId == elevator.Id;
            if (!isPicked && !Passes(elevator, StoreyIndex))
            {
                continue;
            }

            Vector4 color = WallColor;
            float width = 1;
            if (isPicked)
            {
                color = SelectedColor;
                width = 2;
            }
            else if (_hover.Type == PlanPartType.Elevator && _hover.Id == elevator.Id)
            {
                color = HoverColor;
                width = 2;
            }

            Vector2[] shaft = ShaftMaker.GetHole(elevator);
            DrawLoop(overlay, shaft, Storey.Level + 0.02f, color, width, false);
            if (isPicked)
            {
                DrawShaft(overlay, elevator, shaft);
            }
        }
    }

    // The picked one's shaft through every storey it passes, the doors it stops at, and the arrow that turns them.
    private void DrawShaft(OverlayBuilder overlay, PlanElevator elevator, Vector2[] shaft)
    {
        int from = _plan.IndexOf(elevator.From);
        int to = _plan.IndexOf(elevator.To);
        if (from < 0 || to < 0)
        {
            return;
        }

        float low = _plan.Storeys[from].Level;
        float high = _plan.Storeys[to].Level + _plan.Storeys[to].Height;
        for (int i = 0; i < shaft.Length; i++)
        {
            Vector3 foot = ToWorld(new Vector3(shaft[i].X, low, shaft[i].Y));
            Vector3 head = ToWorld(new Vector3(shaft[i].X, high, shaft[i].Y));
            overlay.AddDashedLine(foot, head, SelectedColor, 1.5f);
        }

        float half = ShaftMaker.GetOpening(elevator) / 2;
        float side = (elevator.Depth / 2) + ShaftMaker.Wall;
        Vector2 left = ShaftMaker.ToPlan(elevator, -half, side);
        Vector2 right = ShaftMaker.ToPlan(elevator, half, side);
        for (int i = from; i <= to; i++)
        {
            PlanStorey storey = _plan.Storeys[i];
            if (i != StoreyIndex)
            {
                DrawLoop(overlay, shaft, storey.Level, CutColor, 1.5f, true);
            }

            if (!StopsAt(elevator, i))
            {
                continue;
            }

            float top = storey.Level + MathF.Min(ShaftMaker.DoorHeight, storey.Height);
            Vector3 leftFoot = ToWorld(new Vector3(left.X, storey.Level, left.Y));
            Vector3 leftHead = ToWorld(new Vector3(left.X, top, left.Y));
            Vector3 rightHead = ToWorld(new Vector3(right.X, top, right.Y));
            Vector3 rightFoot = ToWorld(new Vector3(right.X, storey.Level, right.Y));
            overlay.AddLine(leftFoot, leftHead, HandleColor, 2);
            overlay.AddLine(leftHead, rightHead, HandleColor, 2);
            overlay.AddLine(rightHead, rightFoot, HandleColor, 2);
        }

        Vector2 door = ShaftMaker.ToPlan(elevator, 0, side);
        Vector3 inner = ToWorld(new Vector3(door.X, Storey.Level + 0.02f, door.Y));
        Vector3 outer = GetElevatorHead(elevator);
        Vector3 tip = inner + ((outer - inner) * 0.2f);
        overlay.AddLine(outer, tip, HandleColor, 3);
        overlay.AddCone(tip, inner, 7, HandleColor);
        overlay.AddHandle(outer, 5, HandleColor, HandleColor);
    }

    private void LabelElevator(List<ArchitectLabel> labels)
    {
        PlanElevator? elevator = SelectedElevator;
        if (elevator is null)
        {
            return;
        }

        PlanLabelKind kind = PlanLabelKind.Dimension;
        if (IsElevatorDrag)
        {
            kind = PlanLabelKind.Drag;
        }

        Vector3 at = ToWorld(new Vector3(elevator.X, Storey.Level + ShaftMaker.DoorHeight, elevator.Z));
        string says = DescribeElevator(elevator);
        labels.Add(new ArchitectLabel(at, "Elevator", says, kind));
    }
}
