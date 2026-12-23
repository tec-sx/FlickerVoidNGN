using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Vehicles.Files;
using Straylight.Framework;
using Straylight.Framework.Animation.Animators;
using Straylight.Framework.Animation.Procedural;
using Straylight.Framework.Entities;
using Straylight.Framework.Navigation.Movers;

namespace Straylight.Extensions.Vehicles.Seats;

/// <summary>
/// Who sits where. Someone seated is the vehicle's child, their hips on the seat as <see cref="SeatedBody"/> has it, their feet and
/// hands where the seat says; their mover stands still, their body is out of the world, and their animator's parameter for the seat is
/// 1 until they leave.
/// </summary>
public sealed class VehicleSeats
{
    // Degrees the back goes along with hands that move a metre ahead, as a rower's.
    private const float Follows = 55;

    // A hand farther than this, in metres, from where a part turns does not hold that part.
    private const float Holds = 0.6f;

    // Hips that move less than this, in metres, in a vehicle that stands leave everything as it is.
    private const float Settled = 0.001f;

    private readonly Game _game;
    private readonly VehicleTable _vehicles;
    private readonly ExitFinder _exits;
    private readonly ClaimTable _claims = new ClaimTable();
    private readonly Dictionary<Entity, SeatedPerson> _seated = new Dictionary<Entity, SeatedPerson>();

    internal VehicleSeats(Game game, VehicleTable vehicles)
    {
        _game = game;
        _vehicles = vehicles;
        _exits = new ExitFinder(game.Physics, game.Transforms);
    }

    public int GetSeatCount(Entity vehicle)
    {
        return _vehicles.Get(vehicle).File.Seats.Length;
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
        VehicleSeat[] seats = row.File.Seats;
        for (int i = 0; i < seats.Length; i++)
        {
            if (!GetOccupant(vehicle, i).IsNone)
            {
                continue;
            }

            Vector3 stand = Vector3.Transform(seats[i].Stand, world);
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
        return _claims.GetHolder(vehicle, seat, 0);
    }

    /// <summary>Where someone sits; false for one who sits in no vehicle.</summary>
    public bool TryFindSeatOf(Entity who, out Entity vehicle, out int seat)
    {
        SeatedPerson? person;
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
        if (row.IsLocked || !GetOccupant(vehicle, seat).IsNone || _seated.ContainsKey(who) || !_game.Transforms.Has(who) || _vehicles.Has(who))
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
            person.HadCollider = true;
            person.Collider = _game.Physics.GetDescription(who);
            _game.Physics.Shapes.Hold(person.Collider.Shape);
            _game.Physics.RemoveBody(who);
        }

        _seated.Add(who, person);
        _game.Transforms.SetParent(who, vehicle);
        Take(person, seat, who);
        VehicleEvent entered = new VehicleEvent(vehicle, VehicleEventType.Entered, who, seat, 0);
        _vehicles.Tell(in entered);
        return true;
    }

    /// <summary>Takes someone out of their seat and stands them there, their feet at the place; false for one who sits in no vehicle.</summary>
    public bool Unseat(Entity who, Vector3 position, Quaternion rotation)
    {
        SeatedPerson? person;
        if (!_seated.TryGetValue(who, out person))
        {
            return false;
        }

        StandUp(in person.Vehicle.File.Seats[person.Seat], who);
        Forget(who);
        Entity parent = person.Parent;
        if (!parent.IsNone && !_game.Transforms.Has(parent))
        {
            parent = Entity.None;
        }

        _game.Transforms.SetParent(who, parent);
        Vector3 place = position;
        place.Y += _game.Navigation.Movers.GetGroundOffset(who);
        _game.Transforms.SetWorld(who, place, rotation);
        if (person.HadCollider)
        {
            if (!_game.Physics.HasBody(who))
            {
                _game.Physics.AddBody(who, in person.Collider);
            }

            _game.Physics.Shapes.Drop(person.Collider.Shape);
        }

        VehicleEvent left = new VehicleEvent(person.Vehicle.Entity, VehicleEventType.Left, who, person.Seat, 0);
        _vehicles.Tell(in left);
        return true;
    }

    /// <summary>
    /// Has someone who sits be on the way between a place beside the seat, in the vehicle's space, and the seat: 0 is there, 1 seated.
    /// </summary>
    public void Slide(Entity who, in Transform beside, float share)
    {
        SeatedPerson person = _seated[who];
        person.Beside = beside;
        person.Share = share * share * (3 - (2 * share));
        Place(who, person);
    }

    /// <summary>Has someone leave where there is room; false, told as <see cref="VehicleEventType.Blocked"/>, when there is none and they stay.</summary>
    public bool Leave(Entity who)
    {
        SeatedPerson? person;
        if (!_seated.TryGetValue(who, out person))
        {
            return false;
        }

        Entity vehicle = person.Vehicle.Entity;
        Vector3 position;
        Quaternion rotation;
        if (!TryFindExit(vehicle, person.Seat, who, out position, out rotation))
        {
            TellBlocked(vehicle, person.Seat, who);
            return false;
        }

        return Unseat(who, position, rotation);
    }

    /// <summary>
    /// Where someone leaving the seat stands: beside its own door, else at another seat's, else anywhere round the vehicle; on ground
    /// within a metre, with nothing in the way but <paramref name="who"/>, facing away from it. False when there is no such place.
    /// </summary>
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

    /// <summary>After the vehicles and their parts moved and before anybody is posed.</summary>
    internal void Update()
    {
        foreach (KeyValuePair<Entity, SeatedPerson> pair in _seated)
        {
            Place(pair.Key, pair.Value);
        }
    }

    /// <summary>Where a hand's hold is now, in the vehicle's space: it goes with the wheel, the handlebars or the oar nearest to it.</summary>
    internal Vector3 FindHold(Vehicle vehicle, Vector3 hand)
    {
        VehiclePart[] parts = vehicle.File.Parts;
        int held = -1;
        float nearest = Holds;
        for (int i = 0; i < parts.Length; i++)
        {
            VehicleMoveType type = parts[i].Move.Type;
            float distance = Vector3.Distance(parts[i].Move.Pivot, hand);
            if ((type == VehicleMoveType.Steer || type == VehicleMoveType.Oar) && distance < nearest && !vehicle.Parts[i].IsNone)
            {
                nearest = distance;
                held = i;
            }
        }

        if (held < 0)
        {
            return hand;
        }

        Vector3 pivot = parts[held].Move.Pivot;
        return pivot + Vector3.Transform(hand - pivot, _game.Transforms.GetLocal(vehicle.Parts[held]).Rotation);
    }

    /// <summary>
    /// Everyone gets out of a vehicle that is about to go, however little room there is; when it is to be made again from
    /// <paramref name="next"/>, only those whose seat that has not.
    /// </summary>
    internal void Empty(Vehicle vehicle, VehicleFile? next)
    {
        VehicleSeat[] seats = vehicle.File.Seats;
        for (int i = 0; i < seats.Length; i++)
        {
            Entity who = GetOccupant(vehicle.Entity, i);
            if (!who.IsNone && (next is null || next.FindSeat(seats[i].Id) < 0))
            {
                GetOut(who, vehicle);
            }
        }
    }

    /// <summary>After the vehicle was made again from another file: those who sat in it sit in the seats of the same names.</summary>
    internal void SitAgain(Vehicle vehicle, VehicleFile before)
    {
        Span<Entity> people = stackalloc Entity[VehicleFile.MostSeats];
        for (int i = 0; i < before.Seats.Length; i++)
        {
            people[i] = GetOccupant(vehicle.Entity, i);
            _claims.Release(people[i]);
        }

        for (int i = 0; i < before.Seats.Length; i++)
        {
            if (!people[i].IsNone)
            {
                int seat = vehicle.File.FindSeat(before.Seats[i].Id);
                StandUp(in before.Seats[i], people[i]);
                Take(_seated[people[i]], seat, people[i]);
            }
        }
    }

    /// <summary>Leaves the seat of someone empty, with nothing given back: they left it, or were destroyed.</summary>
    internal void Forget(Entity who)
    {
        SeatedPerson? person;
        if (!_seated.Remove(who, out person))
        {
            return;
        }

        _claims.Release(who);
        FollowDriver(person.Vehicle);
    }

    /// <summary>The same for someone destroyed, whose body's shape nobody asks for again.</summary>
    internal void RemoveDestroyed(Entity who)
    {
        SeatedPerson? person;
        if (_seated.TryGetValue(who, out person) && person.HadCollider)
        {
            _game.Physics.Shapes.Drop(person.Collider.Shape);
        }

        Forget(who);
    }

    private void GetOut(Entity who, Vehicle vehicle)
    {
        if (!_game.Entities.IsAlive(who))
        {
            RemoveDestroyed(who);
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

    private void Take(SeatedPerson person, int seat, Entity who)
    {
        person.Seat = seat;
        _claims.Take(person.Vehicle.Entity, seat, who, 0, ClaimTable.Forever);
        FollowDriver(person.Vehicle);
        ref readonly VehicleSeat place = ref person.Vehicle.File.Seats[seat];
        float middle = _game.Navigation.Movers.GetGroundOffset(who);
        person.Body = SeatedBody.Of(middle);
        person.World = default(Matrix4x4);
        Place(who, person);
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
            SeatedBody.Release(animators, who);
        }

        if (place.Hidden)
        {
            _game.Entities.SetActive(who, true);
        }
    }

    private void FollowDriver(Vehicle vehicle)
    {
        int seat = vehicle.Model.DrivingSeat;
        bool isDriven = seat >= 0 && !GetOccupant(vehicle.Entity, seat).IsNone;
        _vehicles.SetDriven(vehicle, isDriven);
    }

    // Hips on the seat, or on the way to it, the feet and the hands where the seat has them; as they were while nothing moved.
    private void Place(Entity who, SeatedPerson person)
    {
        Vehicle vehicle = person.Vehicle;
        ref readonly VehicleSeat seat = ref vehicle.File.Seats[person.Seat];
        AnimatorTable animators = _game.Animation.Animators;
        Transform local = _game.Transforms.GetLocal(who);
        float origin = _game.Navigation.Movers.GetGroundOffset(who);
        Vector3 hips = person.Body.FindHips(animators, who, local.Scale.Y, origin);
        Vector3 left = seat.LeftHand;
        Vector3 right = seat.RightHand;
        if (seat.HasHands)
        {
            left = FindHold(vehicle, left);
            right = FindHold(vehicle, right);
        }

        Matrix4x4 world = _game.Transforms.GetWorld(vehicle.Entity);
        bool isSame = world == person.World && left == person.Hand && Vector3.DistanceSquared(hips, person.Hips) < Settled * Settled;
        if (isSame && person.Share >= 1)
        {
            return;
        }

        person.World = world;
        person.Hips = hips;
        person.Hand = left;
        Quaternion facing = Quaternion.CreateFromAxisAngle(Vector3.UnitY, float.DegreesToRadians(seat.Facing));
        Vector3 ahead = Vector3.Transform(Vector3.UnitZ, facing);
        float reached = Vector3.Dot(left + right - seat.LeftHand - seat.RightHand, ahead) / 2;
        float lean = float.DegreesToRadians(seat.Lean - (Follows * reached));
        float room = seat.Roof > 0 ? seat.Roof - seat.Sit.Y : 0;
        Vector3 feet = person.Body.FindFeet(seat.Sit, facing, lean, room, hips, out local.Rotation);
        Vector3 up = new Vector3(0, origin, 0);
        local.Position = feet + Vector3.Transform(up, local.Rotation);
        if (person.Share < 1)
        {
            local.Position = Vector3.Lerp(person.Beside.Position, local.Position, person.Share);
            local.Rotation = Quaternion.Slerp(person.Beside.Rotation, local.Rotation, person.Share);
        }

        _game.Transforms.SetLocal(who, in local);
        if (!animators.Has(who))
        {
            return;
        }

        Vector3 middle = local.Position + Vector3.Transform(hips - up, local.Rotation);
        middle = Vector3.Transform(middle, world);
        Quaternion looks = _game.Transforms.GetWorldRotation(vehicle.Entity) * facing;
        if (seat.HasFeet)
        {
            Vector3 leftSole = Vector3.Transform(seat.LeftFoot, world);
            Vector3 rightSole = Vector3.Transform(seat.RightFoot, world);
            person.Body.SetLimbs(animators, who, middle, looks, leftSole, rightSole, person.Share);
        }
        else
        {
            person.Body.SetLimbs(animators, who, middle, looks, float.MinValue, person.Share);
        }

        if (seat.HasHands)
        {
            Vector3 leftHold = Vector3.Transform(left, world);
            Vector3 rightHold = Vector3.Transform(right, world);
            person.Body.SetHand(animators, who, middle, looks, true, leftHold, person.Share);
            person.Body.SetHand(animators, who, middle, looks, false, rightHold, person.Share);
        }
    }
}
