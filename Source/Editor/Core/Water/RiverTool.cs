using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Architect;
using Straylight.Editor.Core.Buildings;
using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Landscape;
using Straylight.Editor.Core.Overlays;
using Straylight.Editor.Core.Viewports;
using Straylight.Extensions.Water;

namespace Straylight.Editor.Core.Water;

/// <summary>
/// Draws a river down its course: each point the middle of its surface with a width, a depth and a speed there, set by the bar across
/// the hot point, the mark under it and the arrow before it. It never climbs, and where it falls steeply it is marked with the height.
/// </summary>
public sealed class RiverTool : WaterTool
{
    // A surface that sinks so many metres each metre on is a fall.
    private const float FallSlope = 0.5f;
    private const float LeastFall = 0.4f;

    // Where the marks of depth and speed begin, apart enough to tell them when the river runs toward the eye, and how long a metre a
    // second is, in pixels.
    private const float GapPixels = 22;
    private const float SpeedGapPixels = 42;
    private const float SpeedPixels = 22;
    private const float LeastDepth = 0.05f;
    private const float MostDepth = 30;
    private const float MostSpeed = 12;

    private static readonly Vector4 _white = new Vector4(1, 1, 1, 0.85f);
    private readonly List<Vector2> _profile = new List<Vector2>();

    public RiverTool()
        : base(WaterShapeType.River, "Extensions/Water/Looks/MountainRiver.slwater")
    {
    }

    public override string Id
    {
        get { return "Water.River"; }
    }

    public override string Name
    {
        get { return "River"; }
    }

    public override string Icon
    {
        get { return nameof(LucideIcons.River); }
    }

    public override KeyChord DefaultKey
    {
        get { return new KeyChord(ViewportKey.R); }
    }

    public override string Hint
    {
        get { return "Click down its course, or on it for a point between; drag a point, with Shift up and down, or its marks for width, depth and speed. Delete takes it away, Esc ends the river."; }
    }

    protected override string ShapeWord
    {
        get { return "river"; }
    }

    protected override string PointsField
    {
        get { return "points"; }
    }

    protected override bool IsOutline
    {
        get { return false; }
    }

    protected override bool HasFlow
    {
        get { return true; }
    }

    protected override int LeastPoints
    {
        get { return WaterShape.LeastPoints; }
    }

    protected override int MostPoints
    {
        get { return WaterShape.MostPoints; }
    }

    protected override float BankWidth
    {
        get
        {
            if (Settings.Carves)
            {
                return (float)Settings.Bank;
            }

            return 0;
        }
    }

    /// <summary>The surface from its spring on: metres along it and its height, about a metre apart.</summary>
    public IReadOnlyList<Vector2> Profile
    {
        get
        {
            _profile.Clear();
            float along = 0;
            for (int i = 0; i < Line.Count; i++)
            {
                if (i > 0)
                {
                    along += Vector3.Distance(Line[i], Line[i - 1]);
                }

                _profile.Add(new Vector2(along, Line[i].Y));
            }

            return _profile.ToArray();
        }
    }

    protected override LandscapePoint MakePoint(Vector3 place)
    {
        LandscapePoint point = default;
        point.Place = Hold(Points.Count, place);
        point.Width = (float)Settings.Width;
        point.Depth = (float)Settings.Depth;
        point.Speed = (float)Settings.Speed;
        return point;
    }

    protected override Vector3 Hold(int point, Vector3 place)
    {
        if (point + 1 < Points.Count)
        {
            place.Y = MathF.Max(place.Y, Points[point + 1].Place.Y);
        }

        if (point > 0)
        {
            place.Y = MathF.Min(place.Y, Points[point - 1].Place.Y);
        }

        return place;
    }

    protected override JsonObject CreateRow()
    {
        JsonObject row = base.CreateRow();
        row["carve"] = Settings.Carves;
        row["bank"] = Settings.Bank;
        return row;
    }

    protected override LandscapeHandleType FindHandle(ref int point, ref float least)
    {
        int hot = point;
        LandscapeHandleType found = base.FindHandle(ref point, ref least);
        if (hot < 0 || hot >= Points.Count)
        {
            return found;
        }

        if (Mode.IsNearer(FindDepthMark(hot), ref least))
        {
            found = LandscapeHandleType.Depth;
            point = hot;
        }

        if (Mode.IsNearer(FindSpeedMark(hot), ref least))
        {
            found = LandscapeHandleType.Speed;
            point = hot;
        }

        return found;
    }

    protected override void Drag(LandscapeHandleType held, in ToolBrush brush)
    {
        if (held != LandscapeHandleType.Depth && held != LandscapeHandleType.Speed)
        {
            base.Drag(held, in brush);
            return;
        }

        if (Hot < 0 || Hot >= Points.Count)
        {
            return;
        }

        LandscapePoint point = Points[Hot];
        float pixel = Mode.GetPixel(point.Place);
        if (held == LandscapeHandleType.Depth)
        {
            float height;
            if (Mode.TryPickHeight(point.Place, out height))
            {
                float depth = point.Place.Y - height - (GapPixels * pixel);
                point.Depth = Math.Clamp(MathF.Round(depth * 20) / 20, LeastDepth, MostDepth);
                SetPoint(Hot, in point);
            }

            return;
        }

        Vector3 at;
        if (Mode.TryPickLevel(point.Place.Y, out at))
        {
            float along = Vector3.Dot(at - point.Place, FindDown(Hot)) / pixel;
            float speed = (along - SpeedGapPixels) / SpeedPixels;
            point.Speed = Math.Clamp(MathF.Round(speed * 10) / 10, 0, MostSpeed);
            SetPoint(Hot, in point);
        }
    }

    protected override void DrawHandles(OverlayBuilder overlay, int point)
    {
        base.DrawHandles(overlay, point);
        Vector3 place = Points[point].Place;
        Vector3 bed = FindDepthMark(point);
        overlay.AddDashedLine(place, bed, LandscapeMarks.Hot, OverlayLines.Bold);
        overlay.AddHandle(bed, HandlePixels, LandscapeMarks.Cold, LandscapeMarks.Hot);
        Vector3 tip = FindSpeedMark(point);
        Vector3 back = FindDown(point) * (Mode.GetPixel(place) * 9);
        overlay.AddLine(place, tip - back, LandscapeMarks.Hot, OverlayLines.Handle);
        overlay.AddCone(tip - back, tip, 5.5f, LandscapeMarks.Hot);
    }

    public override void Draw(OverlayBuilder overlay, in ToolBrush brush)
    {
        base.Draw(overlay, in brush);
        for (int from = 0; from + 1 < Line.Count; from++)
        {
            int to = FindFall(from);
            if (to <= from)
            {
                continue;
            }

            float half = Points[0].Width / 2;
            for (int i = from; i <= to; i++)
            {
                Vector3 aside = FindAcross(i) * half;
                overlay.AddLine(Line[i] - aside, Line[i] + aside, _white, OverlayLines.Bold);
            }

            from = to;
        }
    }

    public override void CollectLabels(List<ArchitectLabel> labels)
    {
        for (int from = 0; from + 1 < Line.Count; from++)
        {
            int to = FindFall(from);
            if (to <= from)
            {
                continue;
            }

            float fall = Line[from].Y - Line[to].Y;
            Vector3 place = Vector3.Lerp(Line[from], Line[to], 0.5f);
            place.Y += Mode.GetPixel(place) * GapPixels;
            labels.Add(new ArchitectLabel(place, "Fall " + fall.ToString("0.0") + " m", string.Empty, PlanLabelKind.Dimension));
            from = to;
        }

        if (Hot < 0 || Hot >= Points.Count)
        {
            return;
        }

        LandscapePoint point = Points[Hot];
        switch (Held)
        {
            case LandscapeHandleType.Width:
                AddDragged(labels, point.Place, point.Width.ToString("0.0") + " m");
                break;
            case LandscapeHandleType.Depth:
                AddDragged(labels, FindDepthMark(Hot), point.Depth.ToString("0.00") + " m");
                break;
            case LandscapeHandleType.Speed:
                AddDragged(labels, FindSpeedMark(Hot), point.Speed.ToString("0.0") + " m/s");
                break;
        }
    }

    // The last place of the fall that begins at a place of the line; the place itself where none does.
    private int FindFall(int from)
    {
        int to = from;
        while (to + 1 < Line.Count)
        {
            Vector3 way = Line[to + 1] - Line[to];
            float on = MathF.Sqrt((way.X * way.X) + (way.Z * way.Z));
            if (-way.Y < on * FallSlope)
            {
                break;
            }

            to++;
        }

        if (Line[from].Y - Line[to].Y < LeastFall)
        {
            return from;
        }

        return to;
    }

    private void AddDragged(List<ArchitectLabel> labels, Vector3 place, string text)
    {
        place.Y += Mode.GetPixel(place) * GapPixels;
        labels.Add(new ArchitectLabel(place, text, string.Empty, PlanLabelKind.Drag));
    }

    private Vector3 FindAcross(int place)
    {
        int before = Math.Max(place - 1, 0);
        int after = Math.Min(place + 1, Line.Count - 1);
        Vector3 way = Line[after] - Line[before];
        Vector3 aside = new Vector3(-way.Z, 0, way.X);
        if (aside.LengthSquared() < 1e-6f)
        {
            return Vector3.UnitX;
        }

        return Vector3.Normalize(aside);
    }

    // The way the river runs at a point, level.
    private Vector3 FindDown(int point)
    {
        Vector3 aside = FindAside(point);
        return new Vector3(aside.Z, 0, -aside.X);
    }

    private Vector3 FindDepthMark(int point)
    {
        LandscapePoint at = Points[point];
        float gap = Mode.GetPixel(at.Place) * GapPixels;
        return at.Place - (Vector3.UnitY * (at.Depth + gap));
    }

    private Vector3 FindSpeedMark(int point)
    {
        LandscapePoint at = Points[point];
        float reach = Mode.GetPixel(at.Place) * (SpeedGapPixels + (at.Speed * SpeedPixels));
        return at.Place + (FindDown(point) * reach);
    }
}
