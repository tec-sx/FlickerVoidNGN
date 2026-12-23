using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Straylight.Extensions.Architect.Making;
using Straylight.Extensions.Architect.Plans;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics;
using Straylight.Framework.Graphics.Looks;
using Straylight.Framework.Graphics.Solids;

namespace Straylight.Extensions.Architect;

/// <content>The roofs, and which storeys are shown.</content>
public sealed partial class BuildingTable
{
    private const ulong RoofPart = 13;
    private const ulong GablePart = 14;

    private static readonly List<Vector2[]> NothingAbove = new List<Vector2[]>();

    private readonly RoofMaker _roofs = new RoofMaker();
    private readonly List<Vector2[]> _covered = new List<Vector2[]>();

    /// <summary>
    /// Shows the building up to the storey of the id, open from above: the storeys over it, its ceiling under them and its roofs are not drawn, nor
    /// their bodies changed; -1 shows all of it. It holds until it is told anew, whatever the plan becomes.
    /// </summary>
    public void ShowUpTo(Entity building, int storey)
    {
        Building record = _buildings[building];
        if (record.ShownStorey == storey)
        {
            return;
        }

        record.ShownStorey = storey;
        ShowParts(record);
    }

    private void ShowParts(Building record)
    {
        RenderManager? graphics = _game.Graphics;
        if (graphics is null)
        {
            return;
        }

        MeshLookTable looks = graphics.Meshes;
        int shown = record.Plan.IndexOf(record.ShownStorey);
        int last = record.Plan.Storeys.Count - 1;
        for (int i = 0; i < record.Made.Count; i++)
        {
            MadePart part = record.Made[i];
            if (!looks.Has(part.Entity))
            {
                continue;
            }

            int storey = record.Plan.IndexOf(part.Storey);
            bool covers = part.IsRoof || (part.IsCeiling && shown < last);
            bool visible = shown < 0 || storey < shown || (storey == shown && !covers);
            if (looks.IsVisible(part.Entity) != visible)
            {
                looks.SetVisible(part.Entity, visible);
            }
        }
    }

    private void PlaceRoofs(Entity building, Building record, List<string> problems)
    {
        BuildingPlan plan = record.Plan;
        for (int i = 0; i < plan.Elevators.Count; i++)
        {
            string elevator = plan.Elevators[i].Id.ToString(CultureInfo.InvariantCulture);
            problems.Add("its elevator " + elevator + " is kept in the plan, but elevators are not made yet.");
        }

        for (int i = 0; i < plan.Roofs.Count; i++)
        {
            PlanRoof roof = plan.Roofs[i];
            string number = roof.Id.ToString(CultureInfo.InvariantCulture);
            string what = "its roof " + number;
            int s = plan.IndexOf(roof.Storey);
            if (s < 0)
            {
                problems.Add(what + " stands on a storey that is not in the building, so it is left out.");
                continue;
            }

            if (!FindCovered(plan.Storeys[s], _work[s], roof))
            {
                problems.Add(what + " finds no room on " + plan.GetName(s) + " to cover, so it is left out.");
                continue;
            }

            List<Vector2[]> above = NothingAbove;
            if (s + 1 < plan.Storeys.Count)
            {
                above = _work[s + 1].Outlines;
            }

            _roofs.Make(plan, plan.Storeys[s], roof, _covered, above, what, problems);
            if (_roofs.Roof is not null)
            {
                SolidDescription description = SolidDescription.Of(_roofs.Roof);
                description.Material = roof.Material;
                if (roof.Material.Length == 0)
                {
                    description.Material = plan.Material;
                }

                EntityId id = PartId(RoofPart, 0, (ulong)roof.Id);
                MadePart part = PlacePart(building, record, building, id, "roof", 0, number, Transform.Identity, in description);
                part.Storey = roof.Storey;
                part.IsRoof = true;
            }

            if (_roofs.Fills is not null)
            {
                SolidDescription description = SolidDescription.Of(_roofs.Fills);
                description.Material = plan.Material;
                EntityId id = PartId(GablePart, 0, (ulong)roof.Id);
                MadePart part = PlacePart(building, record, building, id, "gable", 0, number, Transform.Identity, in description);
                part.Storey = roof.Storey;
                part.IsRoof = true;
            }
        }
    }

    // The slabs' outlines the roof covers: the whole storey's, or those over its room.
    private bool FindCovered(PlanStorey storey, StoreyWork work, PlanRoof roof)
    {
        _covered.Clear();
        if (roof.Over.Length == 0)
        {
            _covered.AddRange(work.Outlines);
            return _covered.Count > 0;
        }

        for (int r = 0; r < storey.Rooms.Count; r++)
        {
            if (storey.Rooms[r].Name != roof.Over)
            {
                continue;
            }

            Vector2 at = new Vector2(storey.Rooms[r].X, storey.Rooms[r].Z);
            for (int i = 0; i < work.Outlines.Count; i++)
            {
                if (PlanGeometry.Contains(work.Outlines[i], at))
                {
                    _covered.Add(work.Outlines[i]);
                    return true;
                }
            }
        }

        return false;
    }
}
