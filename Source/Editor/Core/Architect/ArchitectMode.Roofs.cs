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

/// <content>Roofs: put on with a click, then a click on an edge makes it a gable or the low eave, and the handle on the ridge drags the pitch.</content>
public sealed partial class ArchitectMode
{
    private const float EaveReach = 9;
    private const float LeastPitch = 5;
    private const float MostPitch = 70;
    private const float Degrees = 180 / MathF.PI;

    private readonly RoofMaker _roofMaker = new RoofMaker();
    private readonly List<Vector2[]> _roofOutlines = new List<Vector2[]>();
    private readonly List<Vector2[]> _roofAbove = new List<Vector2[]>();
    private readonly List<string> _roofProblems = new List<string>();
    private float _pitchRidge;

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

    // The picked roof's handle takes the pitch, an edge of its rim turns gable or eave; false when neither is under the mouse.
    private bool PressPickedRoof(Vector2 pixel, Ray ray)
    {
        PlanRoof? roof = SelectedRoof;
        if (roof is null || !LayRoof(roof))
        {
            return false;
        }

        Vector3 peak;
        if (roof.Kind != RoofKindType.Flat && TryGetPeak(out peak))
        {
            Vector3 top = ToWorld(peak);
            Vector2 handle = _camera.Project(top, _width, _height);
            if (Vector2.Distance(handle, pixel) <= StairsReach)
            {
                _pitchRidge = _roofMaker.Ridge;
                BeginDrag(ArchitectDragType.Pitch, "Set the roof's pitch", pixel, ray, Storey.Level);
                return true;
            }
        }

        int wall = FindEave(pixel);
        if (wall == 0 || roof.Kind == RoofKindType.Flat)
        {
            return false;
        }

        if (roof.Kind == RoofKindType.Shed)
        {
            roof.Eave = wall;
            string name = wall.ToString(CultureInfo.InvariantCulture);
            ApplyRoof("Lower the roof to wall " + name);
            return true;
        }

        TurnGable(roof, wall);
        return true;
    }

    // The gables chosen by themselves are written down before one is changed; the last one gone leaves a hip roof.
    private void TurnGable(PlanRoof roof, int wall)
    {
        List<int> gables = new List<int>(_roofMaker.GabledWalls);
        bool had = gables.Remove(wall);
        if (!had)
        {
            gables.Add(wall);
        }

        RoofKindType kind = roof.Kind;
        List<int> before = new List<int>(roof.Gables);
        roof.Gables.Clear();
        roof.Gables.AddRange(gables);
        roof.Kind = RoofKindType.Gable;
        if (gables.Count == 0)
        {
            roof.Kind = RoofKindType.Hip;
        }

        LayRoof(roof);
        if (!had && !_roofMaker.GabledWalls.Contains(wall))
        {
            roof.Kind = kind;
            roof.Gables.Clear();
            roof.Gables.AddRange(before);
            Reported?.Invoke("That side cannot end in a gable; it keeps its hip.");
            return;
        }

        ApplyRoof("Change a gable of the roof");
    }

    private bool DragPitch(Vector2 pixel)
    {
        PlanRoof? roof = SelectedRoof;
        Vector3 peak;
        if (roof is null || _pitchRidge < 0.01f || !LayRoof(roof) || !TryGetPeak(out peak))
        {
            return false;
        }

        Vector3 top = ToWorld(peak);
        float perPixel = _camera.WorldUnitsPerPixel(top, _height);
        float raised = (_pressPixel.Y - pixel.Y) * perPixel;
        float ridge = MathF.Max(_pitchRidge + raised, 0);
        float slope = MathF.Tan(roof.Pitch / Degrees) * ridge / _pitchRidge;
        float step = 0.1f;
        if (_snap.IsOn)
        {
            step = 1;
        }

        float angle = MathF.Atan(slope) * Degrees;
        float pitch = MathF.Round(angle / step) * step;
        roof.Pitch = Math.Clamp(pitch, LeastPitch, MostPitch);
        return true;
    }

    // Makes the roof's lines anew, as the building makes the roof; false for one of a single room or of a storey gone.
    private bool LayRoof(PlanRoof roof)
    {
        int storey = _plan.IndexOf(roof.Storey);
        if (storey < 0 || roof.Over.Length > 0)
        {
            return false;
        }

        PlanStoreys.FindOutlines(_plan, storey, _roofOutlines);
        PlanStoreys.FindOutlines(_plan, storey + 1, _roofAbove);
        _roofProblems.Clear();
        _roofMaker.Make(_plan, _plan.Storeys[storey], roof, _roofOutlines, _roofAbove, "roof", _roofProblems);
        return true;
    }

    private bool TryGetPeak(out Vector3 peak)
    {
        peak = Vector3.Zero;
        List<Vector3> lines = _roofMaker.Lines;
        for (int i = 0; i < lines.Count; i++)
        {
            if (i == 0 || lines[i].Y > peak.Y)
            {
                peak = lines[i];
            }
        }

        return lines.Count > 0;
    }

    // The wall under the rim's edge nearest the mouse, 0 with none near.
    private int FindEave(Vector2 pixel)
    {
        int found = 0;
        float nearest = EaveReach;
        for (int e = 0; e < _roofMaker.EaveWalls.Count; e++)
        {
            Vector3 from = ToWorld(_roofMaker.Eaves[e * 2]);
            Vector3 to = ToWorld(_roofMaker.Eaves[(e * 2) + 1]);
            Vector2 start = _camera.Project(from, _width, _height);
            Vector2 end = _camera.Project(to, _width, _height);
            Vector2 along = end - start;
            float length = MathF.Max(along.LengthSquared(), 1);
            float share = Vector2.Dot(pixel - start, along) / length;
            share = Math.Clamp(share, 0, 1);
            Vector2 near = start + (along * share);
            float distance = Vector2.Distance(pixel, near);
            if (distance < nearest)
            {
                nearest = distance;
                found = _roofMaker.EaveWalls[e];
            }
        }

        return found;
    }

    // The eaves, hips and ridges of the roofs, while one is picked or the tool is in hand; the picked one's gables and pitch handle.
    private void DrawRoofs(OverlayBuilder overlay)
    {
        if (_tool != ArchitectToolType.Roof && SelectedType != PlanPartType.Roof)
        {
            return;
        }

        for (int i = 0; i < _plan.Roofs.Count; i++)
        {
            PlanRoof roof = _plan.Roofs[i];
            if (!LayRoof(roof))
            {
                continue;
            }

            bool isPicked = SelectedType == PlanPartType.Roof && SelectedId == roof.Id;
            Vector4 color = WallColor;
            float width = 1.5f;
            if (isPicked)
            {
                color = SelectedColor;
                width = 2.5f;
            }

            for (int e = 1; e < _roofMaker.Lines.Count; e += 2)
            {
                Vector3 from = ToWorld(_roofMaker.Lines[e - 1]);
                Vector3 to = ToWorld(_roofMaker.Lines[e]);
                overlay.AddLine(from, to, color, width);
            }

            if (isPicked)
            {
                DrawRoofHandles(overlay, roof);
            }
        }
    }

    private void DrawRoofHandles(OverlayBuilder overlay, PlanRoof roof)
    {
        for (int e = 0; e < _roofMaker.EaveWalls.Count; e++)
        {
            int wall = _roofMaker.EaveWalls[e];
            bool turned = _roofMaker.GabledWalls.Contains(wall) || (roof.Kind == RoofKindType.Shed && wall == roof.Eave);
            if (turned)
            {
                Vector3 from = ToWorld(_roofMaker.Eaves[e * 2]);
                Vector3 to = ToWorld(_roofMaker.Eaves[(e * 2) + 1]);
                overlay.AddLine(from, to, HandleColor, 3.5f);
            }
        }

        Vector3 peak;
        if (roof.Kind != RoofKindType.Flat && TryGetPeak(out peak))
        {
            Vector3 top = ToWorld(peak);
            overlay.AddHandle(top, 6, Vector4.One, HandleColor);
        }
    }

    private void LabelRoof(List<ArchitectLabel> labels)
    {
        PlanRoof? roof = SelectedRoof;
        Vector3 peak;
        if (roof is null || roof.Kind == RoofKindType.Flat || !LayRoof(roof) || !TryGetPeak(out peak))
        {
            return;
        }

        PlanLabelKind kind = PlanLabelKind.Dimension;
        if (_drag == ArchitectDragType.Pitch)
        {
            kind = PlanLabelKind.Drag;
        }

        string pitch = roof.Pitch.ToString("0.#", CultureInfo.InvariantCulture) + "\u00b0";
        string ridge = "ridge " + Metres(_roofMaker.Ridge) + " m over the walls";
        Vector3 top = ToWorld(peak);
        ArchitectLabel label = new ArchitectLabel(top, pitch, ridge, kind);
        labels.Add(label);
    }
}
