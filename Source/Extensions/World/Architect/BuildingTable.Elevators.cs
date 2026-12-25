using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Straylight.Engine.Graphics.Scene;
using Straylight.Extensions.Architect.Elevators;
using Straylight.Extensions.Architect.Making;
using Straylight.Extensions.Architect.Plans;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Solids;

namespace Straylight.Extensions.Architect;

/// <content>The lifts: their shafts through the storeys, the doors of their stops and their cabs, which <see cref="Elevators"/> moves.</content>
public sealed partial class BuildingTable
{
    private const ulong ShaftPart = 15;
    private const ulong CabPart = 16;
    private const ulong LiftDoorPart = 17;

    private const string LiftMetal = "Engine/Rendering/Materials/Brass.slmat";
    private const string LiftPanel = "Engine/Rendering/Materials/Wood.slmat";
    private const string LiftLamp = "Engine/Rendering/Materials/Bulb.slmat";

    private readonly ShaftMaker _shafts = new ShaftMaker();
    private readonly List<int> _stops = new List<int>();

    /// <summary>The lifts of the loaded buildings, as they stand and move.</summary>
    public ElevatorTable Elevators { get; }

    /// <summary>The place in the plan's storeys of each stop of a lift, the lowest first; fewer than two are no lift.</summary>
    public static void GetStops(BuildingPlan plan, PlanElevator elevator, List<int> into)
    {
        into.Clear();
        int from = plan.IndexOf(elevator.From);
        int to = plan.IndexOf(elevator.To);
        if (from < 0)
        {
            from = 0;
        }

        if (to < 0)
        {
            to = plan.Storeys.Count - 1;
        }

        int lowest = Math.Min(from, to);
        int highest = Math.Max(from, to);
        for (int s = lowest; s <= highest; s++)
        {
            if (s == lowest || s == highest || !elevator.Skips.Contains(plan.Storeys[s].Id))
            {
                into.Add(s);
            }
        }
    }

    // Cuts each lift's way through the floors, and tells what is in it.
    private void CutShafts(BuildingPlan plan, List<string> problems)
    {
        for (int i = 0; i < plan.Elevators.Count; i++)
        {
            PlanElevator elevator = plan.Elevators[i];
            string what = "its elevator " + elevator.Id.ToString(CultureInfo.InvariantCulture);
            GetStops(plan, elevator, _stops);
            if (_stops.Count < 2)
            {
                problems.Add(what + " has one stop left: it is left out.");
                continue;
            }

            int lowest = _stops[0];
            int highest = _stops[^1];
            if (plan.IndexOf(elevator.From) < 0 || plan.IndexOf(elevator.To) < 0)
            {
                problems.Add(what + " names a storey that is not in the building; it runs from " + plan.GetName(lowest) + " to " + plan.GetName(highest) + ".");
            }

            Vector2[] hole = ShaftMaker.GetHole(elevator);
            Vector2 landing = ShaftMaker.ToPlan(elevator, 0, (elevator.Depth / 2) + ShaftMaker.Wall + ElevatorTable.LandingOut);
            for (int s = lowest; s <= highest; s++)
            {
                PlanStorey storey = plan.Storeys[s];
                StoreyWork work = _work[s];
                if (s > lowest)
                {
                    work.FloorCuts.Add(hole);
                    if (elevator.Platform)
                    {
                        work.RailedCuts.Add(hole);
                        work.Gaps.Add(hole[2]);
                        work.Gaps.Add(hole[3]);
                    }
                }

                for (int w = 0; w < storey.Walls.Count; w++)
                {
                    if (StandsIn(storey, storey.Walls[w], hole))
                    {
                        problems.Add("its wall " + storey.Walls[w].Id + " on " + plan.GetName(s) + " runs through the shaft of elevator " + elevator.Id + ".");
                    }
                }

                if (_stops.Contains(s) && !work.HasFloor(landing))
                {
                    problems.Add(what + "'s door on " + plan.GetName(s) + " opens onto no floor.");
                }
            }
        }
    }

    private void PlaceElevators(Entity building, Building record)
    {
        BuildingPlan plan = record.Plan;
        Elevators.Begin(building);
        for (int i = 0; i < plan.Elevators.Count; i++)
        {
            PlanElevator elevator = plan.Elevators[i];
            GetStops(plan, elevator, _stops);
            if (_stops.Count >= 2)
            {
                PlaceElevator(building, record, elevator);
            }
        }

        Elevators.End(building);
    }

    private void PlaceElevator(Entity building, Building record, PlanElevator elevator)
    {
        BuildingPlan plan = record.Plan;
        string what = elevator.Id.ToString(CultureInfo.InvariantCulture);
        ulong number = (ulong)elevator.Id;
        Transform place = Transform.Identity;
        place.Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, elevator.Heading * MathF.PI / 180);
        place.Position = new Vector3(elevator.X, 0, elevator.Z);
        ElevatorStop[] stops = new ElevatorStop[_stops.Count];
        int lowest = _stops[0];
        int highest = _stops[^1];
        int stop = 0;
        for (int s = lowest; s <= highest; s++)
        {
            PlanStorey storey = plan.Storeys[s];
            bool isStop = _stops[stop] == s;
            Transform at = place;
            at.Position.Y = storey.Level;
            if (!elevator.Platform)
            {
                float height = storey.Height;
                if (s < highest)
                {
                    height += plan.Floor;
                }

                Solid? shaft = _shafts.MakeShaft(elevator, height, isStop, s == highest);
                PlaceShaft(building, record, building, PartId(ShaftPart, (ulong)storey.Id, number), "shaft", storey.Id, what, in at, shaft, plan.GetMaterial(plan.InsideMaterial), SolidBodyType.Static);
            }

            if (!isStop)
            {
                continue;
            }

            stops[stop].Storey = storey.Id;
            stops[stop].Level = storey.Level;
            if (stop < elevator.Buttons.Count && !elevator.Buttons[stop].IsNone)
            {
                stops[stop].Button = StandButton(building, elevator, elevator.Buttons[stop], in at);
            }

            if (!elevator.Platform)
            {
                Solid? frame = _shafts.MakeFrame(elevator, storey.Height);
                PlaceShaft(building, record, building, PartId(LiftDoorPart, (ulong)storey.Id, number * 4), "liftFrame", storey.Id, what, in at, frame, LiftMetal, SolidBodyType.None);
                Solid? leaf = _shafts.MakeLeaf(elevator, storey.Height);
                stops[stop].LeafA = PlaceLeaf(building, record, building, storey.Id, elevator, 1, in at, leaf, false);
                stops[stop].LeafB = PlaceLeaf(building, record, building, storey.Id, elevator, 2, in at, leaf, false);
            }

            stop++;
        }

        int rests = _stops.IndexOf(plan.IndexOf(elevator.Rests));
        rests = Math.Max(rests, 0);
        Transform stands = place;
        stands.Position.Y = stops[rests].Level;
        Solid? cab = _shafts.MakeCab(elevator);
        Elevator lift = Elevators.Place(building, elevator, in place, stops, rests);
        lift.Cab = PlaceShaft(building, record, building, PartId(CabPart, 0, number * 8), "cab", 0, what, in stands, cab, LiftPanel, SolidBodyType.Kinematic);
        Solid? rail = _shafts.MakeRail(elevator);
        PlaceShaft(building, record, lift.Cab, PartId(CabPart, 0, (number * 8) + 1), "cabRail", 0, what, Transform.Identity, rail, LiftMetal, SolidBodyType.None);
        if (!elevator.Platform)
        {
            Solid? leaf = _shafts.MakeLeaf(elevator, ShaftMaker.CabHeight);
            lift.CabLeafA = PlaceLeaf(building, record, lift.Cab, 0, elevator, 3, Transform.Identity, leaf, true);
            lift.CabLeafB = PlaceLeaf(building, record, lift.Cab, 0, elevator, 4, Transform.Identity, leaf, true);
            _game.Transforms.SetCarrier(lift.CabLeafA, CarrierReason.Code, true);
            _game.Transforms.SetCarrier(lift.CabLeafB, CarrierReason.Code, true);
            Transform hangs;
            Solid? plate = _shafts.MakeLamp(elevator, out hangs);
            lift.Lamp = PlaceShaft(building, record, lift.Cab, PartId(CabPart, 0, (number * 8) + 2), "cabLamp", 0, what, in hangs, plate, LiftLamp, SolidBodyType.None);
            LightCab(lift.Lamp, elevator);
        }
    }

    private Entity PlaceLeaf(Entity building, Building record, Entity parent, int storey, PlanElevator elevator, int which, in Transform at, Solid? leaf, bool cab)
    {
        Transform local = ElevatorTable.GetLeafPlace(elevator, which % 2 == 0, 0, cab);
        Transform place = local;
        place.Position = at.Position + Vector3.Transform(local.Position, at.Rotation);
        place.Rotation = at.Rotation * local.Rotation;
        SolidBodyType body = SolidBodyType.Kinematic;
        if (cab)
        {
            body = SolidBodyType.None;
        }

        string what = elevator.Id.ToString(CultureInfo.InvariantCulture) + "." + which.ToString(CultureInfo.InvariantCulture);
        EntityId id = PartId(LiftDoorPart, (ulong)storey, ((ulong)elevator.Id * 4) + (ulong)which + (cab ? 0x40000000UL : 0));
        return PlaceShaft(building, record, parent, id, "liftDoor", storey, what, in place, leaf, LiftMetal, body);
    }

    // A piece of a lift that comes out as it was stays where it has moved to.
    private Entity PlaceShaft(Entity building, Building record, Entity parent, EntityId id, string kind, int storey, string what, in Transform place, Solid? solid, string material,
        SolidBodyType body)
    {
        if (solid is null)
        {
            return Entity.None;
        }

        SolidDescription description = SolidDescription.Of(solid);
        description.Material = material;
        description.Body = body;
        description.IsObstacle = body == SolidBodyType.Static;
        MadePart part = PlacePart(building, record, parent, id, kind, storey, what, in place, in description);
        return part.Entity;
    }

    // One lamp a cab, shining down inside it: a cone, so that it costs one shadow view and not six.
    private void LightCab(Entity lamp, PlanElevator elevator)
    {
        if (lamp.IsNone || _game.Lighting.Lights.Has(lamp))
        {
            return;
        }

        SpotLight light = SpotLight.Default();
        light.Color = new Vector3(1, 0.86f, 0.66f);
        light.Intensity = 6;
        light.Range = 6;
        light.InnerConeAngle = 45;
        light.OuterConeAngle = 75;
        light.SourceRadius = 0.15f;
        light.CastsShadows = true;
        _game.Lighting.Lights.AddSpot(lamp, in light);
    }

    private Entity StandButton(Entity building, PlanElevator elevator, EntityId id, in Transform at)
    {
        Entity button = _game.Names.Find(id);
        if (button.IsNone || !_game.Transforms.Has(button))
        {
            return Entity.None;
        }

        Transform local = at;
        local.Position += Vector3.Transform(ShaftMaker.GetButton(elevator), at.Rotation);
        if (_game.Transforms.GetParent(button) != building)
        {
            _game.Transforms.SetParent(button, building);
        }

        _game.Transforms.SetLocal(button, in local);
        return button;
    }
}
