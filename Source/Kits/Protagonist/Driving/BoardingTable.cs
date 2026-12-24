using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Extensions.Vehicles;
using Straylight.Extensions.Vehicles.Files;
using Straylight.Extensions.Vehicles.Seats;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Navigation.Movers;

namespace Straylight.Kits.Driving;

/// <summary>
/// People on their way into and out of vehicles, the player and anyone else alike: they walk to the door, turn to it, open it and slide
/// into the seat; on the way out the vehicle stops first and they step out where there is room. A walk they are sent elsewhere from, or
/// whose vehicle drives off, is given up.
/// </summary>
public sealed class BoardingTable
{
    /// <summary>Seconds from standing beside the seat to sitting in it, and back.</summary>
    public const float SlideSeconds = 0.45f;

    // As long as a door takes to swing open.
    private const float DoorSeconds = 0.35f;

    // A walk ends this near to its place, and counts as there within a bit more.
    private const float Near = 0.15f;
    private const float There = 0.6f;

    // A vehicle faster than this drives away from who walks to it, and one slower is stepped out of.
    private const float Drives = 0.5f;
    private const float Stands = 0.3f;

    private readonly Game _game;
    private readonly VehicleTable _vehicles;
    private readonly List<Boarding> _rows = new List<Boarding>();

    internal BoardingTable(Game game, VehicleTable vehicles)
    {
        _game = game;
        _vehicles = vehicles;
    }

    /// <summary>Whether a door stands open for someone, until they are in or out: a game saved then would have it open for good.</summary>
    internal bool HoldsDoor
    {
        get
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                BoardingStateType state = _rows[i].State;
                if (state != BoardingStateType.Walking && state != BoardingStateType.Stopping)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>How many are on their way.</summary>
    public int Count
    {
        get
        {
            return _rows.Count;
        }
    }

    /// <summary>
    /// Sends someone to a seat, or with -1 to the one that drives, else to the nearest free one; someone who can't walk gets in from
    /// where they are. False when it is locked, taken, on its side, driving, or its doors are all blocked.
    /// </summary>
    public bool Enter(Entity who, Entity vehicle, int seat, bool run)
    {
        VehicleSeats seats = _vehicles.Seats;
        if (!_vehicles.Has(vehicle) || !_game.Transforms.Has(who) || seats.IsSeated(who))
        {
            return false;
        }

        if (seat < 0)
        {
            seat = FindSeat(who, vehicle);
        }

        if (seat < 0 || !CanBoard(vehicle, seat))
        {
            return false;
        }

        Vector3 stand;
        Quaternion facing;
        if (!seats.TryFindExit(vehicle, seat, who, out stand, out facing))
        {
            return false;
        }

        Cancel(who);
        Boarding row = Add(who, vehicle, seat, BoardingStateType.Walking);
        row.Stand = stand;
        row.Door = FindDoor(vehicle, seat, stand);
        MoverTable movers = _game.Navigation.Movers;
        if (movers.Has(who))
        {
            movers.MoveTo(who, stand, run, Near);
        }

        return true;
    }

    /// <summary>
    /// Has someone get out: the vehicle they drive is braked to a stand first, and a passenger waits for one. False for one who sits in
    /// none or is on the way out already.
    /// </summary>
    public bool Leave(Entity who)
    {
        Entity vehicle;
        int seat;
        if (!_vehicles.Seats.TryFindSeatOf(who, out vehicle, out seat))
        {
            Cancel(who);
            return false;
        }

        int at = Find(who);
        if (at >= 0)
        {
            if (_rows[at].State != BoardingStateType.Entering)
            {
                return false;
            }

            _vehicles.Seats.Slide(who, in _rows[at].Beside, 1);
            _vehicles.OpenDoor(vehicle, _rows[at].Door, false);
            _rows.RemoveAt(at);
        }

        Add(who, vehicle, seat, BoardingStateType.Stopping);
        return true;
    }

    /// <summary>Gives up a walk to a vehicle or a stop to get out; whoever slides in or out already goes on.</summary>
    public void Cancel(Entity who)
    {
        int at = Find(who);
        if (at < 0)
        {
            return;
        }

        Boarding row = _rows[at];
        if (row.State == BoardingStateType.Entering || row.State == BoardingStateType.Leaving)
        {
            return;
        }

        if (row.State == BoardingStateType.Opening)
        {
            _vehicles.OpenDoor(row.Vehicle, row.Door, false);
        }

        if (row.State != BoardingStateType.Stopping)
        {
            Stay(who);
        }

        _rows.RemoveAt(at);
    }

    /// <summary>What they are at; <see cref="BoardingStateType.Seated"/> for one who sits and is not on the way.</summary>
    public BoardingStateType GetState(Entity who)
    {
        int at = Find(who);
        if (at >= 0)
        {
            return _rows[at].State;
        }

        if (_vehicles.Seats.IsSeated(who))
        {
            return BoardingStateType.Seated;
        }

        return BoardingStateType.None;
    }

    /// <summary>The vehicle they sit in or are on the way to, or none.</summary>
    public Entity GetVehicle(Entity who)
    {
        int at = Find(who);
        if (at >= 0)
        {
            return _rows[at].Vehicle;
        }

        Entity vehicle;
        int seat;
        _vehicles.Seats.TryFindSeatOf(who, out vehicle, out seat);
        return vehicle;
    }

    internal void Update(float seconds)
    {
        for (int i = _rows.Count - 1; i >= 0; i--)
        {
            Boarding row = _rows[i];
            row.Seconds += seconds;
            bool goesOn = IsUnderWay(row) && Step(row);
            if (!goesOn)
            {
                _rows.RemoveAt(i);
            }
        }
    }

    // False, and the door shut, once who it is about or their vehicle is gone, or somebody else put them in or out.
    private bool IsUnderWay(Boarding row)
    {
        if (!_vehicles.Has(row.Vehicle))
        {
            return false;
        }

        Entity vehicle;
        int seat;
        _vehicles.Seats.TryFindSeatOf(row.Who, out vehicle, out seat);
        bool sits = row.State != BoardingStateType.Walking && row.State != BoardingStateType.Opening;
        if (_game.Entities.IsAlive(row.Who) && (vehicle == row.Vehicle) == sits)
        {
            return true;
        }

        _vehicles.OpenDoor(row.Vehicle, row.Door, false);
        return false;
    }

    // False once there is nothing left to do.
    private bool Step(Boarding row)
    {
        switch (row.State)
        {
            case BoardingStateType.Walking:
                return Walk(row);
            case BoardingStateType.Opening:
                return Open(row);
            case BoardingStateType.Stopping:
                return Stop(row);
            case BoardingStateType.Entering:
                return Slide(row);
            default:
                if (Slide(row))
                {
                    return true;
                }

                _vehicles.Seats.Unseat(row.Who, row.Stand, row.Facing);
                _vehicles.OpenDoor(row.Vehicle, row.Door, false);
                return false;
        }
    }

    private bool Walk(Boarding row)
    {
        if (!CanBoard(row.Vehicle, row.Seat))
        {
            Stay(row.Who);
            return false;
        }

        MoverTable movers = _game.Navigation.Movers;
        if (!movers.Has(row.Who))
        {
            return Reach(row);
        }

        MoverStateType state = movers.GetState(row.Who);
        if (state == MoverStateType.Walking)
        {
            Vector3 goal = movers.GetDestination(row.Who);
            return Vector3.DistanceSquared(goal, row.Stand) < There * There;
        }

        Vector3 ground = movers.GetGround(row.Who);
        Vector2 off = new Vector2(ground.X - row.Stand.X, ground.Z - row.Stand.Z);
        if (state != MoverStateType.Idle || off.LengthSquared() > There * There)
        {
            _vehicles.Seats.TellBlocked(row.Vehicle, row.Seat, row.Who);
            return false;
        }

        Vector3 middle = _game.Transforms.GetWorldPosition(row.Vehicle);
        Matrix4x4 world = _game.Transforms.GetWorld(row.Vehicle);
        VehicleFile file = _vehicles.GetFile(row.Vehicle);
        Vector3 sit = Vector3.Transform(file.Seats[row.Seat].Sit, world);
        sit.Y = middle.Y;
        movers.Face(row.Who, sit);
        return Reach(row);
    }

    private bool Reach(Boarding row)
    {
        _vehicles.OpenDoor(row.Vehicle, row.Door, true);
        row.State = BoardingStateType.Opening;
        row.Seconds = 0;
        return true;
    }

    private bool Open(Boarding row)
    {
        if (!CanBoard(row.Vehicle, row.Seat))
        {
            _vehicles.OpenDoor(row.Vehicle, row.Door, false);
            Stay(row.Who);
            return false;
        }

        if (row.Door.Length > 0 && row.Seconds < DoorSeconds)
        {
            return true;
        }

        Matrix4x4 world = _game.Transforms.GetWorld(row.Who);
        if (!_vehicles.Seats.Seat(row.Vehicle, row.Seat, row.Who))
        {
            _vehicles.OpenDoor(row.Vehicle, row.Door, false);
            return false;
        }

        row.Beside = ToLocal(row, in world);
        Begin(row, BoardingStateType.Entering);
        return true;
    }

    private bool Stop(Boarding row)
    {
        if (_vehicles.Seats.FindDrivingSeat(row.Vehicle) == row.Seat)
        {
            VehicleControls still = new VehicleControls();
            still.Brake = 1;
            _vehicles.SetControls(row.Vehicle, in still);
        }

        float speed = _vehicles.GetSpeed(row.Vehicle);
        if (MathF.Abs(speed) > Stands)
        {
            return true;
        }

        if (!_vehicles.Seats.TryFindExit(row.Vehicle, row.Seat, row.Who, out row.Stand, out row.Facing))
        {
            _vehicles.Seats.TellBlocked(row.Vehicle, row.Seat, row.Who);
            return false;
        }

        row.Door = FindDoor(row.Vehicle, row.Seat, row.Stand);
        _vehicles.OpenDoor(row.Vehicle, row.Door, true);
        Vector3 place = row.Stand;
        place.Y += _game.Navigation.Movers.GetGroundOffset(row.Who);
        Matrix4x4 world = Matrix4x4.CreateFromQuaternion(row.Facing) * Matrix4x4.CreateTranslation(place);
        row.Beside = ToLocal(row, in world);
        Begin(row, BoardingStateType.Leaving);
        return true;
    }

    private void Begin(Boarding row, BoardingStateType state)
    {
        row.State = state;
        row.Seconds = 0;
        if (state == BoardingStateType.Leaving && row.Door.Length > 0)
        {
            row.Seconds = -DoorSeconds;
        }

        Slide(row);
    }

    // True while they are between standing and sitting.
    private bool Slide(Boarding row)
    {
        float share = Math.Clamp(row.Seconds / SlideSeconds, 0, 1);
        float down = share;
        if (row.State == BoardingStateType.Leaving)
        {
            down = 1 - share;
        }

        _vehicles.Seats.Slide(row.Who, in row.Beside, down);
        if (share < 1)
        {
            return true;
        }

        if (row.State == BoardingStateType.Entering)
        {
            _vehicles.OpenDoor(row.Vehicle, row.Door, false);
        }

        return false;
    }

    private Transform ToLocal(Boarding row, in Matrix4x4 world)
    {
        Matrix4x4 vehicle = _game.Transforms.GetWorld(row.Vehicle);
        Matrix4x4 back;
        Matrix4x4.Invert(vehicle, out back);
        Matrix4x4 local = world * back;
        Transform place = Transform.Identity;
        Matrix4x4.Decompose(local, out place.Scale, out place.Rotation, out place.Position);
        return place;
    }

    private bool CanBoard(Entity vehicle, int seat)
    {
        float speed = _vehicles.GetSpeed(vehicle);
        bool stands = MathF.Abs(speed) <= Drives && !_vehicles.IsOverturned(vehicle);
        return stands && !_vehicles.IsLocked(vehicle) && _vehicles.Seats.GetOccupant(vehicle, seat).IsNone;
    }

    private void Stay(Entity who)
    {
        if (_game.Navigation.Movers.Has(who))
        {
            _game.Navigation.Movers.Stop(who);
        }
    }

    private int FindSeat(Entity who, Entity vehicle)
    {
        VehicleSeats seats = _vehicles.Seats;
        int driving = seats.FindDrivingSeat(vehicle);
        if (driving >= 0 && seats.GetOccupant(vehicle, driving).IsNone)
        {
            return driving;
        }

        Vector3 near = _game.Transforms.GetWorldPosition(who);
        return seats.FindFreeSeat(vehicle, near);
    }

    // The door of the seat they stand beside, which is another's when their own is blocked.
    private string FindDoor(Entity vehicle, int seat, Vector3 stand)
    {
        Matrix4x4 world = _game.Transforms.GetWorld(vehicle);
        VehicleSeat[] seats = _vehicles.GetFile(vehicle).Seats;
        float best = 1;
        string door = string.Empty;
        for (int i = 0; i < seats.Length; i++)
        {
            Vector3 beside = Vector3.Transform(seats[i].Stand, world);
            float distance = Vector3.DistanceSquared(beside, stand);
            if (i == seat)
            {
                distance *= 0.5f;
            }

            if (distance < best)
            {
                best = distance;
                door = seats[i].Door;
            }
        }

        return door;
    }

    private Boarding Add(Entity who, Entity vehicle, int seat, BoardingStateType state)
    {
        Boarding row = new Boarding();
        row.Who = who;
        row.Vehicle = vehicle;
        row.Seat = seat;
        row.State = state;
        _rows.Add(row);
        return row;
    }

    private int Find(Entity who)
    {
        for (int i = 0; i < _rows.Count; i++)
        {
            if (_rows[i].Who == who)
            {
                return i;
            }
        }

        return -1;
    }
}
