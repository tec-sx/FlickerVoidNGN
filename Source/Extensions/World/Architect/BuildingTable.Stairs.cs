using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using Straylight.Extensions.Architect.Making;
using Straylight.Extensions.Architect.Plans;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Solids;

namespace Straylight.Extensions.Architect;

/// <content>What joins the storeys: the stairs, the holes in the floors and the railings round them.</content>
public sealed partial class BuildingTable
{
    private const ulong StairsPart = 11;
    private const ulong RailPart = 12;

    // The paths' ground shrinks by whole cells from every edge, so a way over a stair needs this much, more when it runs across the cells.
    private const float LeastSquare = 1.2f;
    private const float LeastAskew = 1.6f;

    private readonly StairsMaker _stairs = new StairsMaker();
    private readonly HoleRails _holeRails = new HoleRails();
    private float _turn;
    private readonly List<RailLine> _rails = new List<RailLine>();
    private readonly List<Vector2> _wallPath = new List<Vector2>();
    private readonly List<Vector2[]> _stairsHole = new List<Vector2[]>();

    // Works out every storey's areas, stairs and lifts, then what each cuts out of the floors and ceilings of others.
    private void Prepare(Entity building, BuildingPlan plan, List<string> problems)
    {
        Vector3 way = Vector3.Transform(Vector3.UnitZ, _game.Transforms.GetWorldRotation(building));
        _turn = MathF.Atan2(way.X, way.Z) * 180 / MathF.PI;
        while (_work.Count < plan.Storeys.Count)
        {
            _work.Add(new StoreyWork());
        }

        for (int s = 0; s < plan.Storeys.Count; s++)
        {
            _work[s].Begin(plan, plan.Storeys[s], _rooms);
        }

        for (int s = 0; s < plan.Storeys.Count; s++)
        {
            PlanStorey storey = plan.Storeys[s];
            StoreyWork work = _work[s];
            if (s + 1 < plan.Storeys.Count)
            {
                work.CeilingCuts.AddRange(_work[s + 1].Outlines);
            }

            for (int i = 0; i < storey.Holes.Count; i++)
            {
                PlanHole hole = storey.Holes[i];
                if (PlanGeometry.CrossesItself(hole.Points))
                {
                    problems.Add("its hole " + hole.Id + " on " + plan.GetName(s) + " crosses itself, so it is left out.");
                    continue;
                }

                Vector2[] points = hole.Points;
                work.FloorCuts.Add(points);
                work.AddHole(new ReadOnlySpan<Vector2[]>(in points));
                if (hole.Railing)
                {
                    work.RailedCuts.Add(hole.Points);
                }
            }

            for (int i = 0; i < storey.Stairs.Count; i++)
            {
                LayStairs(plan, s, storey.Stairs[i], problems);
            }
        }

        CutShafts(plan, problems);
    }

    private void LayStairs(BuildingPlan plan, int s, PlanStairs stairs, List<string> problems)
    {
        string what = "its stairs " + stairs.Id + " on " + plan.GetName(s);
        if (s + 1 == plan.Storeys.Count)
        {
            problems.Add(what + " lead nowhere: there is no storey above.");
            return;
        }

        StoreyWork work = _work[s];
        StoreyWork above = _work[s + 1];
        PlanStorey upper = plan.Storeys[s + 1];
        StairsLayout layout = work.TakeLayout();
        float climb = upper.Level - plan.Storeys[s].Level;
        if (!layout.Lay(stairs, climb, plan.Floor))
        {
            problems.Add(what + " cannot be made: " + layout.Problem + ".");
            return;
        }

        work.Stairs.Add(layout);
        _stairsHole.Clear();
        layout.GetHole(_stairsHole);
        above.FloorCuts.AddRange(_stairsHole);
        above.AddHole(CollectionsMarshal.AsSpan(_stairsHole));
        above.Gaps.Add(layout.ArrivalFrom);
        above.Gaps.Add(layout.ArrivalTo);
        if (stairs.HoleRailing)
        {
            above.RailedCuts.AddRange(_stairsHole);
        }

        float least = LeastSquare;
        float askew = MathF.Abs(MathF.IEEERemainder(stairs.Heading + _turn, 90));
        if (askew > 3 || stairs.Kind == StairsKindType.Spiral)
        {
            least = LeastAskew;
        }

        if (stairs.Width < least - 0.001f)
        {
            string width = stairs.Width.ToString("0.##", CultureInfo.InvariantCulture);
            string needed = least.ToString("0.##", CultureInfo.InvariantCulture);
            problems.Add(what + " are " + width + " m wide: people may not get up them (" + needed + " m at least there).");
        }

        Vector3 foot = layout.Walkline[0];
        if (!work.HasFloor(new Vector2(foot.X, foot.Z)))
        {
            problems.Add(what + " start in the open: there is no floor at their foot.");
        }

        Vector2 landed = ((layout.ArrivalFrom + layout.ArrivalTo) / 2) + (layout.ArrivalWay * 0.3f);
        if (!above.HasFloor(landed))
        {
            problems.Add(what + " arrive in the open on " + plan.GetName(s + 1) + ": there is no floor at their top.");
        }

        TellWalls(plan, s, layout, what, problems);
    }

    // A wall that stands where the stair or the hole over it is.
    private void TellWalls(BuildingPlan plan, int s, StairsLayout layout, string what, List<string> problems)
    {
        PlanStorey storey = plan.Storeys[s];
        for (int w = 0; w < storey.Walls.Count; w++)
        {
            bool runs = false;
            for (int t = 0; t < layout.TreadCount && !runs; t++)
            {
                runs = StandsIn(storey, storey.Walls[w], layout.GetTread(t));
            }

            if (runs)
            {
                problems.Add(what + " run through wall " + storey.Walls[w].Id + ".");
            }
        }

        PlanStorey upper = plan.Storeys[s + 1];
        for (int w = 0; w < upper.Walls.Count; w++)
        {
            bool over = false;
            for (int h = 0; h < _stairsHole.Count && !over; h++)
            {
                over = StandsIn(upper, upper.Walls[w], _stairsHole[h]);
            }

            if (over)
            {
                problems.Add("its wall " + upper.Walls[w].Id + " on " + plan.GetName(s + 1) + " stands over the opening of stairs " + layout.Stairs.Id + ".");
            }
        }
    }

    private bool StandsIn(PlanStorey storey, PlanWall wall, ReadOnlySpan<Vector2> outline)
    {
        if (!PlanGeometry.TryGetPath(storey, wall, _wallPath))
        {
            return false;
        }

        float inside = 0;
        for (int i = 1; i < _wallPath.Count; i++)
        {
            inside += PlanGeometry.GetInside(outline, _wallPath[i - 1], _wallPath[i]);
        }

        return inside > 0.05f;
    }

    private void PlaceSlabs(Entity building, Building record, StoreyWork work, List<Vector2[]> cuts, ulong kind, string name, int storey, bool lowest, float bottom)
    {
        _slabMaker.Make(work.Outlines, bottom, record.Plan.Floor, cuts, _slabs);
        for (int i = 0; i < _slabs.Count; i++)
        {
            Solid? slab = _slabs[i];
            if (slab is null)
            {
                continue;
            }

            EntityId id = PartId(kind, (ulong)storey, (ulong)i);
            string number = SlabNumber(i);
            PlaceSolid(building, record, id, name, storey, number, slab, record.Plan.Material);
            if (kind == FloorPart)
            {
                PlaceFinish(building, record, PartId(FinishPart + kind, (ulong)storey, (ulong)i), storey, name + number, slab, true);
            }

            if (kind == CeilingPart || !lowest)
            {
                PlaceFinish(building, record, PartId(PaintPart + kind, (ulong)storey, (ulong)i), storey, name + number, slab, false);
            }
        }
    }

    // The boards on a slab, or the paint under it, where the plan names a material for them.
    private void PlaceFinish(Entity building, Building record, EntityId id, int storey, string what, Solid slab, bool over)
    {
        string kind = "boards";
        string material = record.Plan.FloorMaterial;
        if (!over)
        {
            kind = "paint";
            material = record.Plan.InsideMaterial;
        }

        if (material.Length == 0)
        {
            return;
        }

        Solid? finish = _linings.MakeFinish(slab, over);
        if (finish is null)
        {
            return;
        }

        SolidDescription description = LookOf(finish, material);
        description.SharesTexture = true;
        description.Bends = _bends;
        MadePart part = PlacePart(building, record, building, id, kind, storey, what, Transform.Identity, in description);
        part.IsCeiling = what.StartsWith("ceiling", StringComparison.Ordinal);
    }

    // The storey's stairs with their rails, and the rails round the holes in its floor.
    private void PlaceStairs(Entity building, Building record, int s)
    {
        PlanStorey storey = record.Plan.Storeys[s];
        StoreyWork work = _work[s];
        ulong number = (ulong)storey.Id;
        for (int i = 0; i < work.Stairs.Count; i++)
        {
            StairsLayout layout = work.Stairs[i];
            string what = layout.Stairs.Id.ToString(CultureInfo.InvariantCulture);
            Solid? made = _stairs.Make(layout, storey.Level);
            if (made is null)
            {
                continue;
            }

            EntityId id = PartId(StairsPart, number, (ulong)layout.Stairs.Id);
            SolidDescription description = SolidDescription.Of(made);
            description.Material = record.Plan.GetMaterial(record.Plan.FloorMaterial);
            description.BodyShape = _stairs.MakeRamp(layout, storey.Level);
            PlacePart(building, record, building, id, "stairs", storey.Id, what, Transform.Identity, in description);
            Solid? rail = _stairs.MakeRail(layout.Rails, storey.Level);
            if (rail is not null)
            {
                EntityId railId = PartId(RailPart, number, (ulong)layout.Stairs.Id);
                PlaceSolid(building, record, railId, "rail", storey.Id, what, rail, record.Plan.GetMaterial(record.Plan.TrimMaterial));
            }
        }

        _rails.Clear();
        _holeRails.Find(record.Plan, storey, work, _rails);
        Solid? round = _stairs.MakeRail(_rails, storey.Level);
        if (round is not null)
        {
            EntityId roundId = PartId(RailPart, number, 0);
            PlaceSolid(building, record, roundId, "rail", storey.Id, string.Empty, round, record.Plan.GetMaterial(record.Plan.TrimMaterial));
        }
    }
}
