using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Vehicles.Boats;
using Straylight.Extensions.Vehicles.Files;
using Straylight.Framework;
using Straylight.Framework.Animation.Animators;
using Straylight.Framework.Entities;
using Straylight.Framework.Navigation.Movers;
using Straylight.Framework.Physics.Bodies;

namespace Straylight.Extensions.Vehicles.Seats;

/// <summary>
/// Who sits where. Someone seated is the vehicle's child at the seat, so they ride at no cost; their mover stands still, their body
/// is out of the world, and their animator's parameter for the seat is 1 until they leave.
/// </summary>
public sealed class VehicleSeats
{
    /// <summary>The names a driver's arms are reached by (<see cref="AnimatorTable.SetTarget"/>).</summary>
    private const string LeftArm = "Arm.Left";
    private const string RightArm = "Arm.Right";

    private readonly Game _game;
    private readonly VehicleTable _vehicles;
    private readonly ExitFinder _exits;
    private readonly Dictionary<Entity, SeatedPerson> _seated = new Dictionary<Entity, SeatedPerson>();

    internal VehicleSeats(Game game, VehicleTable vehicles)
    {
        _game = game;
        _vehicles = vehicles;
        _exits = new ExitFinder(game.Physics, game.Transforms);
    }

    public int GetSeatCount(Entity vehicle)
    {
        return _vehicles.Get(vehicle).Occupants.Length;
    }

    /// <summary>The seat of the name, or -1.</summary>
    public int FindSeat(Entity vehicle, string id)
    {
        return _vehicles.Get(vehicle).File.FindSeat(id);
    }

    /// <summary>The seat that drives, or -1.</summary>
    public int FindDrivingSeat(Entity vehicle)
    {
        return _vehicles.Get(vehicle).Model.DrivingSeat;
    }

    /// <summary>The free seat one gets into nearest to the point, or -1.</summary>
    public int FindFreeSeat(Entity vehicle, Vector3 near)
    {
        Vehicle row = _vehicles.Get(vehicle);
        Matrix4x4 world = _game.Transforms.GetWorld(vehicle);
        int best = -1;
        float nearest = float.MaxValue;
        for (int i = 0; i < row.Occupants.Length; i++)
        {
            if (!row.Occupants[i].IsNone)
            {
                continue;
            }

            Vector3 stand = Vector3.Transform(row.File.Seats[i].Stand, world);
            float distance = Vector3.DistanceSquared(stand, near);
            if (distance < nearest)
            {
                nearest = distance;
                best = i;
            }
        }

        return best;
    }

    /// <summary>Who sits there, or none.</summary>
    public Entity GetOccupant(Entity vehicle, int seat)
    {
        return _vehicles.Get(vehicle).Occupants[seat];
    }

    /// <summary>Where someone sits; false for one who sits in no vehicle.</summary>
    public bool TryFindSeatOf(Entity who, out Entity vehicle, out int seat)
    {
        SeatedPerson person;
        if (_seated.TryGetValue(who, out person))
        {
            vehicle = person.Vehicle.Entity;
            seat = person.Seat;
            return true;
        }

        vehicle = Entity.None;
        seat = -1;
        return false;
    }

    public bool IsSeated(Entity who)
    {
        return _seated.ContainsKey(who);
    }

    /// <summary>
    /// Puts someone in a seat at once, wherever they were; false when it is taken, the vehicle is locked or they sit somewhere already.
    /// </summary>
    public bool Seat(Entity vehicle, int seat, Entity who)
    {
        Vehicle row = _vehicles.Get(vehicle);
        if (row.IsLocked || !row.Occupants[seat].IsNone || _seated.ContainsKey(who) || !_game.Transforms.Has(who) || _vehicles.Has(who))
        {
            return false;
        }

        SeatedPerson person = new SeatedPerson();
        person.Vehicle = row;
        person.Seat = seat;
        person.Parent = _game.Transforms.GetParent(who);
        MoverTable movers = _game.Navigation.Movers;
        if (movers.Has(who))
        {
            movers.Stop(who);
        }

        if (_game.Physics.HasBody(who))
        {
            person.HadBody = true;
            person.Body = _game.Physics.GetDescription(who);
            _game.Physics.Shapes.Hold(person.Body.Shape);
            _game.Physics.RemoveBody(who);
        }

        _seated.Add(who, person);
        _game.Transforms.SetParent(who, vehicle);
        SitDown(row, seat, who);
        _vehicles.SetOccupant(row, seat, who);
        VehicleEvent entered = new VehicleEvent(vehicle, VehicleEventType.Entered, who, seat, 0);
        _vehicles.Tell(in entered);
        return true;
    }

    /// <summary>Takes someone out of their seat and stands them there, their feet at the place; false for one who sits in no vehicle.</summary>
    public bool Unseat(Entity who, Vector3 position, Quaternion rotation)
    {
        SeatedPerson person;
        if (!_seated.Remove(who, out person))
        {
            return false;
        }

        _vehicles.SetOccupant(person.Vehicle, person.Seat, Entity.None);
        StandUp(in person.Vehicle.File.Seats[person.Seat], who);
        Entity parent = person.Parent;
        if (!parent.IsNone && !_game.Transforms.Has(parent))
        {
            parent = Entity.None;
        }

        _game.Transforms.SetParent(who, parent);
        Vector3 place = position + new Vector3(0, FeetBelow(who), 0);
        _game.Transforms.SetWorld(who, place, rotation);
        if (person.HadBody)
        {
            if (!_game.Physics.HasBody(who))
            {
                _game.Physics.AddBody(who, in person.Body);
            }

            _game.Physics.Shapes.Drop(person.Body.Shape);
        }

        VehicleEvent left = new VehicleEvent(person.Vehicle.Entity, VehicleEventType.Left, who, person.Seat, 0);
        _vehicles.Tell(in left);
        return true;
    }

    /// <summary>Has someone leave where there is room; false, told as <see cref="VehicleEventType.Blocked"/>, when there is none and they stay.</summary>
    public bool Leave(Entity who)
    {
        SeatedPerson person;
        if (!_seated.TryGetValue(who, out person))
        {
            return false;
        }

        Entity vehicle = person.Vehicle.Entity;
        Vector3 position;
        Quaternion rotation;
        if (!TryFindExit(vehicle, person.Seat, out position, out rotation))
        {
            TellBlocked(vehicle, person.Seat, who);
            return false;
        }

        return Unseat(who, position, rotation);
    }

    /// <summary>
    /// Where someone leaving the seat stands: beside its own door, else at another seat's, else anywhere round the vehicle; on ground
    /// within a metre, with nothing in the way, facing away from it. False when there is no such place.
    /// </summary>
    public bool TryFindExit(Entity vehicle, int seat, out Vector3 position, out Quaternion rotation)
    {
        return TryFindExit(vehicle, seat, Entity.None, out position, out rotation);
    }

    /// <summary>The same for someone who may stand there already, as one who walks up to get in.</summary>
    public bool TryFindExit(Entity vehicle, int seat, Entity who, out Vector3 position, out Quaternion rotation)
    {
        Vehicle row = _vehicles.Get(vehicle);
        return _exits.TryFind(row, seat, who, out position, out rotation);
    }

    /// <summary>Tells that someone could not get in or out for want of room or a way, as <see cref="VehicleEventType.Blocked"/>.</summary>
    public void TellBlocked(Entity vehicle, int seat, Entity who)
    {
        VehicleEvent blocked = new VehicleEvent(vehicle, VehicleEventType.Blocked, who, seat, 0);
        _vehicles.Tell(in blocked);
    }

    /// <summary>The driver's hands follow the wheel they hold.</summary>
    internal void MoveHands(Vehicle vehicle)
    {
        if (!vehicle.IsDriven)
        {
            return;
        }

        int seat = vehicle.Model.DrivingSeat;
        Entity who = vehicle.Occupants[seat];
        if (!vehicle.File.Seats[seat].HasHands || !_game.Animation.Animators.Has(who))
        {
            return;
        }

        Vector3 left;
        Vector3 right;
        GetHands(vehicle, out left, out right);
        Matrix4x4 world = _game.Transforms.GetWorld(vehicle.Entity);
        SetHand(who, LeftArm, left, in world);
        SetHand(who, RightArm, right, in world);
    }

    /// <summary>Where the driver's hands are as the steering is turned now, or each on the oar of its side, in the vehicle's space.</summary>
    internal static void GetHands(Vehicle vehicle, out Vector3 left, out Vector3 right)
    {
        ref readonly VehicleSeat place = ref vehicle.File.Seats[vehicle.Model.DrivingSeat];
        left = place.LeftHand;
        right = place.RightHand;
        if (vehicle.File.Boat is not null && vehicle.File.Boat.StrokeSeconds > 0)
        {
            left = OnOar(vehicle, left);
            right = OnOar(vehicle, right);
            return;
        }

        int wheel = vehicle.Model.SteeringPart;
        if (wheel < 0)
        {
            return;
        }

        VehicleMove move = vehicle.File.Parts[wheel].Move;
        Quaternion turned = VehicleTable.TurnOf(in move, vehicle.Moved[wheel]);
        left = move.Pivot + Vector3.Transform(left - move.Pivot, turned);
        right = move.Pivot + Vector3.Transform(right - move.Pivot, turned);
    }

    private static Vector3 OnOar(Vehicle vehicle, Vector3 hand)
    {
        VehiclePart[] parts = vehicle.File.Parts;
        for (int i = 0; i < parts.Length; i++)
        {
            VehicleMove move = parts[i].Move;
            if (move.Type == VehicleMoveType.Oar && move.Pivot.X * hand.X > 0)
            {
                Quaternion turned = OarStroke.Turn(in move, vehicle);
                return move.Pivot + Vector3.Transform(hand - move.Pivot, turned);
            }
        }

        return hand;
    }

    /// <summary>
    /// Everyone gets out of a vehicle that is about to go, however little room there is; when it is to be made again from
    /// <paramref name="next"/>, only those whose seat that has not.
    /// </summary>
    internal void Empty(Vehicle vehicle, VehicleFile? next)
    {
        for (int i = 0; i < vehicle.Occupants.Length; i++)
        {
            Entity who = vehicle.Occupants[i];
            if (who.IsNone || (next is not null && next.FindSeat(vehicle.File.Seats[i].Id) >= 0))
            {
                continue;
            }

            GetOut(who, vehicle);
        }
    }

    /// <summary>After the vehicle was made again from another file: those who sat in it sit in the seats of the same names.</summary>
    internal void SitAgain(Vehicle vehicle, VehicleFile before, Entity[] occupants)
    {
        for (int i = 0; i < occupants.Length; i++)
        {
            Entity who = occupants[i];
            if (who.IsNone)
            {
                continue;
            }

            SeatedPerson person = _seated[who];
            person.Seat = vehicle.File.FindSeat(before.Seats[i].Id);
            _seated[who] = person;
            StandUp(in before.Seats[i], who);
            SitDown(vehicle, person.Seat, who);
            _vehicles.SetOccupant(vehicle, person.Seat, who);
        }
    }

    /// <summary>Someone who was destroyed leaves their seat empty.</summary>
    internal void Forget(Entity who)
    {
        SeatedPerson person;
        if (!_seated.Remove(who, out person))
        {
            return;
        }

        _vehicles.SetOccupant(person.Vehicle, person.Seat, Entity.None);
        if (person.HadBody)
        {
            _game.Physics.Shapes.Drop(person.Body.Shape);
        }
    }

    private void GetOut(Entity who, Vehicle vehicle)
    {
        if (!_game.Entities.IsAlive(who))
        {
            Forget(who);
            return;
        }

        SeatedPerson person = _seated[who];
        Vector3 position = _game.Transforms.GetWorldPosition(who);
        Quaternion rotation = _game.Transforms.GetWorldRotation(who);
        Vector3 stand;
        Quaternion facing;
        if (_game.Entities.IsAlive(vehicle.Entity) && _exits.TryFind(vehicle, person.Seat, who, out stand, out facing))
        {
            position = stand;
            rotation = facing;
        }

        Unseat(who, position, rotation);
    }

    private void SitDown(Vehicle vehicle, int seat, Entity who)
    {
        ref readonly VehicleSeat place = ref vehicle.File.Seats[seat];
        Transform local = _game.Transforms.GetLocal(who);
        local.Position = place.Sit + new Vector3(0, FeetBelow(who), 0);
        local.Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, float.DegreesToRadians(place.Facing));
        _game.Transforms.SetLocal(who, in local);
        AnimatorTable animators = _game.Animation.Animators;
        if (animators.Has(who) && place.Parameter.Length > 0)
        {
            animators.SetParameter(who, place.Parameter, 1);
        }

        if (place.Hidden)
        {
            _game.Entities.SetActive(who, false);
        }
    }

    private void StandUp(in VehicleSeat place, Entity who)
    {
        AnimatorTable animators = _game.Animation.Animators;
        if (animators.Has(who))
        {
            animators.ClearParameter(who, place.Parameter);
            if (place.HasHands)
            {
                animators.ClearTarget(who, LeftArm);
                animators.ClearTarget(who, RightArm);
            }
        }

        if (place.Hidden)
        {
            _game.Entities.SetActive(who, true);
        }
    }

    private void SetHand(Entity who, string arm, Vector3 place, in Matrix4x4 vehicle)
    {
        Vector3 point = Vector3.Transform(place, vehicle);
        AnimationTarget target = AnimationTarget.At(point);
        _game.Animation.Animators.SetTarget(who, arm, in target);
    }

    // How far a person's origin is over their feet.
    private float FeetBelow(Entity who)
    {
        MoverTable movers = _game.Navigation.Movers;
        if (!movers.Has(who))
        {
            return 0;
        }

        MoverDescription description = movers.GetDescription(who);
        return description.GroundOffset;
    }
}
