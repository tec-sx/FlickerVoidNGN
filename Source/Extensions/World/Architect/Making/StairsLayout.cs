using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Extensions.Architect.Plans;

namespace Straylight.Extensions.Architect.Making;

/// <summary>
/// One stair laid out in the plan: its treads as flat outlines, each a step higher than the one before, the hole it needs in the floor
/// above, the lines its rails run along and the one its last step ends at. Everything else about a stair is made from this.
/// </summary>
public sealed class StairsLayout
{
    public const int MostSteps = 64;

    /// <summary>How thick the plates of an open stair are.</summary>
    public const float Plate = 0.05f;

    /// <summary>The radius of a spiral's pole.</summary>
    public const float Pole = 0.1f;

    /// <summary>How high a rail is over the steps.</summary>
    public const float RailHeight = 0.9f;

    /// <summary>How high a rail is over a floor or a landing.</summary>
    public const float GuardHeight = 1;

    private const float RailOut = 0.025f;

    // A spiral turns less than once, so no tread is over another and a landing is left between its last tread and its first.
    private const float MostTurned = 5.2f;

    private readonly List<Vector2> _points = new List<Vector2>();
    private readonly List<float> _climbs = new List<float>();
    private readonly List<int> _starts = new List<int>();
    private readonly List<float> _tops = new List<float>();
    private readonly List<Vector3> _walkline = new List<Vector3>();
    private readonly List<RailLine> _rails = new List<RailLine>();
    private Vector2 _origin;
    private Vector2 _along;
    private Vector2 _left;
    private float _side;
    private int _landing;
    private int _cutFrom;
    private readonly Vector2[] _polygon = new Vector2[8];

    /// <summary>The stair as laid last.</summary>
    public PlanStairs Stairs { get; private set; } = new PlanStairs(0, 0, 0);

    /// <summary>Why the stair could not be laid; empty when it was.</summary>
    public string Problem { get; private set; } = string.Empty;

    /// <summary>Its risers: one more than its treads, as the last ends on the floor above.</summary>
    public int Steps { get; private set; }

    /// <summary>The height of each step.</summary>
    public float Rise { get; private set; }

    /// <summary>The depth of each tread where one walks.</summary>
    public float Tread { get; private set; }

    /// <summary>The treads of the first run, before the corner; all of them for a stair without one.</summary>
    public int FirstRun { get; private set; }

    /// <summary>The last riser's ends on the floor above, the left one first as one climbs.</summary>
    public Vector2 ArrivalFrom { get; private set; }

    public Vector2 ArrivalTo { get; private set; }

    /// <summary>The way one goes where the stair ends.</summary>
    public Vector2 ArrivalWay { get; private set; }

    public int TreadCount
    {
        get
        {
            return _tops.Count;
        }
    }

    /// <summary>The middle of every tread at its height over the lower floor, then of the arrival.</summary>
    public List<Vector3> Walkline
    {
        get
        {
            return _walkline;
        }
    }

    /// <summary>The lines its flights' rails run along, over the lower floor.</summary>
    public List<RailLine> Rails
    {
        get
        {
            return _rails;
        }
    }

    /// <summary>
    /// Lays the stair for a climb from floor to floor, the upper one <paramref name="slab"/> thick; false with <see cref="Problem"/>
    /// set when its numbers make no stair.
    /// </summary>
    public bool Lay(PlanStairs stairs, float climb, float slab)
    {
        Stairs = stairs;
        Problem = string.Empty;
        _points.Clear();
        _climbs.Clear();
        _starts.Clear();
        _tops.Clear();
        _walkline.Clear();
        _rails.Clear();
        _landing = -1;
        _cutFrom = 0;
        Climb = climb;
        Slab = slab;
        float angle = stairs.Heading * MathF.PI / 180;
        _along = new Vector2(MathF.Sin(angle), MathF.Cos(angle));
        _left = PlanGeometry.Left(_along);
        _origin = new Vector2(stairs.X, stairs.Z);
        // X and Z seen from above run the other way round than a plan's: who climbs has the right hand where the plan has its left.
        _side = -1;
        if (stairs.TurnsRight)
        {
            _side = 1;
        }

        int steps = Math.Max(3, (int)MathF.Ceiling((climb / stairs.Rise) - 0.0001f));
        Steps = steps;
        Rise = climb / steps;
        Tread = stairs.Tread;
        FirstRun = steps - 1;
        if (steps > MostSteps)
        {
            Problem = steps + " steps are too many (64 at most)";
            return false;
        }

        bool laid = true;
        switch (stairs.Kind)
        {
            case StairsKindType.L:
                laid = LayL(stairs);
                break;
            case StairsKindType.U:
                laid = LayU(stairs);
                break;
            case StairsKindType.Spiral:
                LaySpiral(stairs);
                break;
            default:
                LayStraight(stairs);
                break;
        }

        if (!laid)
        {
            return false;
        }

        for (int i = 0; i < _tops.Count; i++)
        {
            Vector2 middle = GetMiddle(i);
            _walkline.Add(new Vector3(middle.X, _tops[i], middle.Y));
        }

        Vector2 arrival = (ArrivalFrom + ArrivalTo) / 2;
        _walkline.Add(new Vector3(arrival.X, climb, arrival.Y));
        return true;
    }

    /// <summary>The height from floor to floor it was laid for.</summary>
    public float Climb { get; private set; }

    private float Slab { get; set; }

    /// <summary>A tread's outline, counter-clockwise, valid until the next call.</summary>
    public ReadOnlySpan<Vector2> GetTread(int tread)
    {
        int start = _starts[tread];
        int end = _points.Count;
        if (tread + 1 < _starts.Count)
        {
            end = _starts[tread + 1];
        }

        _points.CopyTo(start, _polygon, 0, end - start);
        return new ReadOnlySpan<Vector2>(_polygon, 0, end - start);
    }

    /// <summary>
    /// How high one is over the lower floor at a corner of the tread, walking up the stair as if it were a ramp: each run rises evenly
    /// from the floor or landing it leaves to the one it reaches, within half a step of the treads' tops along its middle.
    /// </summary>
    public float GetWalked(int tread, int corner)
    {
        if (tread == _landing)
        {
            return _tops[tread];
        }

        int first = 0;
        int count = _tops.Count;
        float from = 0;
        float to = Climb;
        if (_landing >= 0 && tread < _landing)
        {
            count = _landing;
            to = _tops[_landing];
        }
        else if (_landing >= 0)
        {
            first = _landing + 1;
            count -= first;
            from = _tops[_landing];
        }

        float along = tread - first + _climbs[_starts[tread] + corner];
        return from + ((to - from) * along / count);
    }

    /// <summary>How high a tread's top is over the lower floor.</summary>
    public float GetTop(int tread)
    {
        return _tops[tread];
    }

    public bool IsLanding(int tread)
    {
        return tread == _landing;
    }

    public void GetBounds(out Vector2 min, out Vector2 max)
    {
        Vector2[] all = _points.ToArray();
        PlanGeometry.GetBounds(all, out min, out max);
    }

    /// <summary>
    /// Adds the outlines the floor above is open over: those of the treads with less than the headroom under it, each grown by the
    /// margin and none past the line where the stair ends. They overlap.
    /// </summary>
    public void GetHole(List<Vector2[]> into)
    {
        float least = Climb - Slab - Stairs.Headroom;
        Span<Vector2> grown = stackalloc Vector2[8];
        Span<Vector2> cut = stackalloc Vector2[12];
        Span<float> distances = stackalloc float[8];
        distances.Fill(MathF.Max(Stairs.Margin, 0.002f));
        for (int i = 0; i < _tops.Count; i++)
        {
            if (_tops[i] <= least)
            {
                continue;
            }

            ReadOnlySpan<Vector2> tread = GetTread(i);
            int count = tread.Length;
            PlanGeometry.Offset(tread, distances.Slice(0, count), grown);
            if (i < _cutFrom)
            {
                Vector2[] whole = grown.Slice(0, count).ToArray();
                into.Add(whole);
                continue;
            }

            int kept = CutBeyond(grown.Slice(0, count), cut);
            if (kept >= 3)
            {
                Vector2[] part = cut.Slice(0, kept).ToArray();
                into.Add(part);
            }
        }
    }

    // Keeps what lies before the arrival's line.
    private int CutBeyond(ReadOnlySpan<Vector2> loop, Span<Vector2> into)
    {
        int written = 0;
        for (int i = 0; i < loop.Length; i++)
        {
            Vector2 point = loop[i];
            Vector2 next = loop[(i + 1) % loop.Length];
            float at = Vector2.Dot(point - ArrivalFrom, ArrivalWay);
            float then = Vector2.Dot(next - ArrivalFrom, ArrivalWay);
            if (at <= 0)
            {
                into[written] = point;
                written++;
            }

            if ((at < 0 && then > 0) || (at > 0 && then < 0))
            {
                into[written] = Vector2.Lerp(point, next, at / (at - then));
                written++;
            }
        }

        return written;
    }

    // A point so far along the first run and so far to the side the stair turns to.
    private Vector2 At(float along, float aside)
    {
        return _origin + (_along * along) + (_left * (aside * _side));
    }

    // A tread, with how far each corner is from where it is entered (0) to where it is left (1).
    private void AddTread(ReadOnlySpan<Vector2> points, ReadOnlySpan<float> climbs)
    {
        int count = points.Length;
        bool backwards = PlanGeometry.SignedArea(points) < 0;
        _starts.Add(_points.Count);
        for (int i = 0; i < count; i++)
        {
            int at = i;
            if (backwards)
            {
                at = count - 1 - i;
            }

            _points.Add(points[at]);
            _climbs.Add(climbs[at]);
        }

        _tops.Add((_tops.Count + 1) * Rise);
    }

    private void AddRectangle(float alongFrom, float alongTo, float asideFrom, float asideTo, bool aside)
    {
        ReadOnlySpan<float> climbs = new float[] { 0, 1, 1, 0 };
        if (aside)
        {
            climbs = new float[] { 0, 0, 1, 1 };
        }

        Span<Vector2> points = stackalloc Vector2[4];
        points[0] = At(alongFrom, asideFrom);
        points[1] = At(alongTo, asideFrom);
        points[2] = At(alongTo, asideTo);
        points[3] = At(alongFrom, asideTo);
        AddTread(points, climbs);
    }

    private void AddLanding(float turn, float depth, float asideFrom, float asideTo)
    {
        ReadOnlySpan<float> level = new float[] { 0.5f, 0.5f, 0.5f, 0.5f };
        Span<Vector2> points = stackalloc Vector2[4];
        points[0] = At(turn, asideFrom);
        points[1] = At(turn + depth, asideFrom);
        points[2] = At(turn + depth, asideTo);
        points[3] = At(turn, asideTo);
        _landing = _tops.Count;
        AddTread(points, level);
    }

    private void SetArrival(Vector2 one, Vector2 other, Vector2 way)
    {
        ArrivalWay = way;
        ArrivalFrom = one;
        ArrivalTo = other;
        Vector2 left = PlanGeometry.Left(way);
        if (Vector2.Dot(one - other, left) < 0)
        {
            ArrivalFrom = other;
            ArrivalTo = one;
        }
    }

    // Whether the side of the stair, the inner one of its turn or the outer, has a rail.
    private bool HasRail(bool inner)
    {
        RailSideType wanted = RailSideType.Left;
        if (inner == Stairs.TurnsRight)
        {
            wanted = RailSideType.Right;
        }

        return Stairs.Railing == RailSideType.Both || Stairs.Railing == wanted;
    }

    // A rail along a run: from the step it starts over to the one it ends over.
    private void AddFlightRail(Vector2 from, Vector2 to, float fromStep, float toStep)
    {
        Vector3 start = new Vector3(from.X, fromStep * Rise, from.Y);
        Vector3 end = new Vector3(to.X, toStep * Rise, to.Y);
        _rails.Add(new RailLine(start, end, RailHeight, Rise));
    }

    private void AddLandingRail(Vector2 from, Vector2 to, float step)
    {
        if (Vector2.Distance(from, to) < 0.2f)
        {
            return;
        }

        Vector3 start = new Vector3(from.X, step * Rise, from.Y);
        Vector3 end = new Vector3(to.X, step * Rise, to.Y);
        _rails.Add(new RailLine(start, end, GuardHeight, 0));
    }

    private void LayStraight(PlanStairs stairs)
    {
        int treads = Steps - 1;
        float half = stairs.Width / 2;
        for (int i = 0; i < treads; i++)
        {
            AddRectangle(i * Tread, (i + 1) * Tread, -half, half, false);
        }

        float end = treads * Tread;
        SetArrival(At(end, half), At(end, -half), _along);
        float rail = half + RailOut;
        if (HasRail(true))
        {
            AddFlightRail(At(0, rail), At(end, rail), 1, Steps);
        }

        if (HasRail(false))
        {
            AddFlightRail(At(0, -rail), At(end, -rail), 1, Steps);
        }
    }

    // The treads of the first run, as told or half of those there are, with one at least left for the other.
    private bool SetFirstRun(PlanStairs stairs, int corner, string form)
    {
        int most = Steps - 2 - corner;
        if (most < 1)
        {
            Problem = Steps + " steps are too few for " + form + " (" + (corner + 3) + " at least)";
            return false;
        }

        int run = (Steps - 1 - corner) / 2;
        if (stairs.FirstRun > 0)
        {
            run = (int)MathF.Round(stairs.FirstRun / Tread);
        }

        FirstRun = Math.Clamp(run, 1, most);
        return true;
    }

    private bool LayL(PlanStairs stairs)
    {
        int corner = 1;
        string form = "an L";
        if (stairs.Winders)
        {
            corner = 3;
            form = "an L with winders";
        }

        if (!SetFirstRun(stairs, corner, form))
        {
            return false;
        }

        float width = stairs.Width;
        float half = width / 2;
        float depth = width;
        if (!stairs.Winders)
        {
            depth = MathF.Max(stairs.Landing, width);
        }

        int run = FirstRun;
        float turn = run * Tread;
        for (int i = 0; i < run; i++)
        {
            AddRectangle(i * Tread, (i + 1) * Tread, -half, half, false);
        }

        if (stairs.Winders)
        {
            AddWinders(turn, width);
        }
        else
        {
            AddLanding(turn, depth, -half, half);
        }

        _cutFrom = run + corner;
        int second = Steps - 1 - run - corner;
        float inner = turn + depth - width;
        float outer = turn + depth;
        for (int i = 0; i < second; i++)
        {
            AddRectangle(inner, outer, half + (i * Tread), half + ((i + 1) * Tread), true);
        }

        float end = half + (second * Tread);
        SetArrival(At(inner, end), At(outer, end), _left * _side);
        int landed = run + 1;
        int leaves = run + corner + 1;
        if (HasRail(true))
        {
            AddFlightRail(At(0, half + RailOut), At(turn, half + RailOut), 1, landed);
            if (!stairs.Winders)
            {
                AddLandingRail(At(turn, half + RailOut), At(inner, half + RailOut), landed);
            }

            AddFlightRail(At(inner - RailOut, half + RailOut), At(inner - RailOut, end), leaves, Steps);
        }

        if (HasRail(false))
        {
            float rail = half + RailOut;
            AddFlightRail(At(0, -rail), At(turn, -rail), 1, landed);
            if (stairs.Winders)
            {
                AddFlightRail(At(turn, -rail), At(outer + RailOut, -rail), landed, landed + 1.5f);
                AddFlightRail(At(outer + RailOut, -rail), At(outer + RailOut, half), landed + 1.5f, leaves);
            }
            else
            {
                AddLandingRail(At(turn, -rail), At(outer + RailOut, -rail), landed);
                AddLandingRail(At(outer + RailOut, -rail), At(outer + RailOut, half), landed);
            }

            AddFlightRail(At(outer + RailOut, half), At(outer + RailOut, end), leaves, Steps);
        }

        return true;
    }

    // The corner's square as three wedges about its inner corner, a third of the turn each.
    private void AddWinders(float turn, float width)
    {
        float half = width / 2;
        float third = width * MathF.Tan(MathF.PI / 6);
        Vector2 inner = At(turn, half);
        Vector2 first = At(turn, -half);
        Vector2 second = At(turn + third, -half);
        Vector2 outer = At(turn + width, -half);
        Vector2 beyond = At(turn + width, half - third);
        Vector2 last = At(turn + width, half);
        ReadOnlySpan<float> climbs = new float[] { 0.5f, 0, 1 };
        ReadOnlySpan<float> middle = new float[] { 0.5f, 0, 0.5f, 1 };
        Span<Vector2> points = stackalloc Vector2[4];
        points[0] = inner;
        points[1] = first;
        points[2] = second;
        AddTread(points.Slice(0, 3), climbs);
        points[1] = second;
        points[2] = outer;
        points[3] = beyond;
        AddTread(points, middle);
        points[1] = beyond;
        points[2] = last;
        AddTread(points.Slice(0, 3), climbs);
    }

    private bool LayU(PlanStairs stairs)
    {
        if (!SetFirstRun(stairs, 1, "a U"))
        {
            return false;
        }

        float width = stairs.Width;
        float half = width / 2;
        float depth = MathF.Max(stairs.Landing, width);
        int run = FirstRun;
        float turn = run * Tread;
        float near = half + stairs.Gap;
        float far = near + width;
        for (int i = 0; i < run; i++)
        {
            AddRectangle(i * Tread, (i + 1) * Tread, -half, half, false);
        }

        AddLanding(turn, depth, -half, far);
        _cutFrom = run + 1;
        int second = Steps - 2 - run;
        for (int i = 0; i < second; i++)
        {
            AddRectangle(turn - (i * Tread), turn - ((i + 1) * Tread), near, far, false);
        }

        float end = turn - (second * Tread);
        SetArrival(At(end, near), At(end, far), -_along);
        int landed = run + 1;
        if (HasRail(true))
        {
            AddFlightRail(At(0, half + RailOut), At(turn, half + RailOut), 1, landed);
            AddLandingRail(At(turn - RailOut, half), At(turn - RailOut, near), landed);
            AddFlightRail(At(turn, near - RailOut), At(end, near - RailOut), landed + 1, Steps);
        }

        if (HasRail(false))
        {
            float back = turn + depth + RailOut;
            AddFlightRail(At(0, -half - RailOut), At(turn, -half - RailOut), 1, landed);
            AddLandingRail(At(turn, -half - RailOut), At(back, -half - RailOut), landed);
            AddLandingRail(At(back, -half - RailOut), At(back, far + RailOut), landed);
            AddLandingRail(At(back, far + RailOut), At(turn, far + RailOut), landed);
            AddFlightRail(At(turn, far + RailOut), At(end, far + RailOut), landed + 1, Steps);
        }

        return true;
    }

    // Round the pole, its treads as deep as told along their middles, or as deep as one turn leaves.
    private void LaySpiral(PlanStairs stairs)
    {
        float outer = Pole + stairs.Width;
        float walk = Pole + (stairs.Width / 2);
        int treads = Steps - 1;
        float step = MathF.Min(Tread / walk, MostTurned / treads);
        Tread = step * walk;
        ReadOnlySpan<float> climbs = new float[] { 0, 0, 0.5f, 1, 1 };
        Span<Vector2> points = stackalloc Vector2[5];
        for (int i = 0; i < treads; i++)
        {
            float from = i * step;
            float to = (i + 1) * step;
            points[0] = Round(Pole, from);
            points[1] = Round(outer, from);
            points[2] = Round(outer, (from + to) / 2);
            points[3] = Round(outer, to);
            points[4] = Round(Pole, to);
            AddTread(points, climbs);
        }

        float end = treads * step;
        _cutFrom = Math.Max(0, treads - (int)(MathF.PI / 2 / step));
        Vector2 way = (_along * -MathF.Sin(end)) + (_left * (_side * MathF.Cos(end)));
        SetArrival(Round(Pole, end), Round(outer, end), way);
        if (Stairs.Railing == RailSideType.None)
        {
            return;
        }

        for (int i = 0; i < treads; i++)
        {
            AddFlightRail(Round(outer + RailOut, i * step), Round(outer + RailOut, (i + 1) * step), i + 1, i + 2);
        }
    }

    // A point so far from the pole, turned so far from the way of the first riser.
    private Vector2 Round(float radius, float angle)
    {
        return At(radius * MathF.Cos(angle), radius * MathF.Sin(angle));
    }

    private Vector2 GetMiddle(int tread)
    {
        ReadOnlySpan<Vector2> points = GetTread(tread);
        Vector2 sum = Vector2.Zero;
        for (int i = 0; i < points.Length; i++)
        {
            sum += points[i];
        }

        return sum / points.Length;
    }
}
