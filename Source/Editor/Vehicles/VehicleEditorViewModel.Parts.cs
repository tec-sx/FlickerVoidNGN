using System;
using System.Collections.Generic;
using System.Numerics;

using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Vehicles;
using Straylight.Editor.Creations;
using Straylight.Extensions.Vehicles.Files;

namespace Straylight.Editor.Vehicles;

/// <summary>What of the vehicle is chosen, in the view or in the outliner, and its rows: a part of the body, an axle, a seat or the mass.</summary>
public sealed partial class VehicleEditorViewModel
{
    private const string NoDoor = "None";

    private const float SeatWidth = 0.7f;

    public string ChosenName
    {
        get
        {
            if (Part is null)
            {
                return string.Empty;
            }

            return Part.Name;
        }
    }

    public string ChosenIcon
    {
        get
        {
            if (Part is null)
            {
                return nameof(LucideIcons.Cube);
            }

            return Part.Icon;
        }
    }

    public bool HasChosen
    {
        get { return Part is not null; }
    }

    public bool IsAxleChosen
    {
        get { return FindAxle() >= 0; }
    }

    public bool IsMassChosen
    {
        get { return ChosenId == VehicleHandle.MassId; }
    }

    public bool IsSeatChosen
    {
        get { return FindSeat() >= 0; }
    }

    public bool IsPartChosen
    {
        get { return _file.FindPart(ChosenId) >= 0; }
    }

    /// <summary>Whether the part chosen opens as a door.</summary>
    public bool IsDoorChosen
    {
        get
        {
            int part = _file.FindPart(ChosenId);
            return part >= 0 && _file.Parts[part].Move.Type == VehicleMoveType.Door;
        }
    }

    public bool IsDriven
    {
        get
        {
            int axle = FindAxle();
            return axle >= 0 && _file.Wheels.Axles[axle].Driven;
        }
        set
        {
            int axle = FindAxle();
            if (axle >= 0 && value != IsDriven)
            {
                _file.Wheels.Axles[axle].Driven = value;
                Keep();
            }
        }
    }

    public double AxleSteer
    {
        get
        {
            int axle = FindAxle();
            if (axle < 0)
            {
                return 0;
            }

            return Math.Round(_file.Wheels.Axles[axle].Steer);
        }
        set
        {
            _file.Wheels.Axles[FindAxle()].Steer = (float)value;
            Keep();
        }
    }

    public double AxlePlace
    {
        get
        {
            int axle = FindAxle();
            if (axle < 0)
            {
                return 0;
            }

            return Math.Round(_file.Wheels.Axles[axle].Z, 2);
        }
        set
        {
            VehicleReshape.MoveAxle(_file, FindAxle(), (float)value);
            Keep();
        }
    }

    public double MassHeight
    {
        get { return Math.Round(_file.CenterOfMass.Y, 2); }
        set
        {
            _file.CenterOfMass.Y = (float)value;
            Keep();
        }
    }

    public double MassForward
    {
        get { return Math.Round(_file.CenterOfMass.Z, 2); }
        set
        {
            _file.CenterOfMass.Z = (float)value;
            Keep();
        }
    }

    public double SeatAcross
    {
        get { return Math.Round(GetSeat().Sit.X, 2); }
        set { MoveSeat(new Vector3((float)value - GetSeat().Sit.X, 0, 0)); }
    }

    public double SeatHeight
    {
        get { return Math.Round(GetSeat().Sit.Y, 2); }
        set { MoveSeat(new Vector3(0, (float)value - GetSeat().Sit.Y, 0)); }
    }

    public double SeatForward
    {
        get { return Math.Round(GetSeat().Sit.Z, 2); }
        set { MoveSeat(new Vector3(0, 0, (float)value - GetSeat().Sit.Z)); }
    }

    /// <summary>Whether whoever sits in the seat drives; the seat that did before no longer does.</summary>
    public bool SeatDrives
    {
        get { return GetSeat().Drives; }
        set
        {
            int chosen = FindSeat();
            if (chosen < 0 || value == SeatDrives)
            {
                return;
            }

            for (int i = 0; i < _file.Seats.Length; i++)
            {
                _file.Seats[i].Drives = value && i == chosen;
            }

            Keep();
        }
    }

    public bool SeatHides
    {
        get { return GetSeat().Hidden; }
        set
        {
            int chosen = FindSeat();
            if (chosen >= 0 && value != SeatHides)
            {
                _file.Seats[chosen].Hidden = value;
                Keep();
            }
        }
    }

    /// <summary>The parts that are doors by name, and none.</summary>
    public IReadOnlyList<string> Doors { get; private set; } = Array.Empty<string>();

    public string SeatDoor
    {
        get
        {
            string door = GetSeat().Door;
            if (string.IsNullOrEmpty(door))
            {
                return NoDoor;
            }

            return GetName(door);
        }
        set
        {
            int chosen = FindSeat();
            if (chosen < 0 || value is null || value == SeatDoor)
            {
                return;
            }

            string door = string.Empty;
            for (int i = 0; i < _file.Parts.Length; i++)
            {
                if (GetName(_file.Parts[i].Id) == value)
                {
                    door = _file.Parts[i].Id;
                }
            }

            _file.Seats[chosen].Door = door;
            Keep();
        }
    }

    public bool ComesOff
    {
        get
        {
            int part = _file.FindPart(ChosenId);
            return part >= 0 && _file.Parts[part].Detaches;
        }
        set
        {
            int part = _file.FindPart(ChosenId);
            if (part >= 0 && value != ComesOff)
            {
                _file.Parts[part].Detaches = value;
                Keep();
            }
        }
    }

    /// <summary>How far the door chosen opens, in degrees, whichever way it turns.</summary>
    public double DoorAngle
    {
        get
        {
            int part = _file.FindPart(ChosenId);
            if (part < 0)
            {
                return 0;
            }

            return Math.Round(Math.Abs(_file.Parts[part].Move.Angle));
        }
        set
        {
            ref VehicleMove move = ref _file.Parts[_file.FindPart(ChosenId)].Move;
            move.Angle = MathF.CopySign((float)value, move.Angle);
            Keep();
        }
    }

    public bool CanRemove
    {
        get
        {
            if (IsAxleChosen)
            {
                return _file.Wheels.Axles.Length > 2;
            }

            return IsSeatChosen || (IsPartChosen && _file.Parts.Length > 1);
        }
    }

    public bool CanAddAxle
    {
        get { return HasWheels && !Leans && _file.Wheels.Axles.Length < VehicleWheels.MostAxles; }
    }

    public bool CanAddSeat
    {
        get { return _file.Seats.Length < VehicleFile.MostSeats; }
    }

    /// <summary>Adds an axle right behind the last one, driven and sprung as that is.</summary>
    [RelayCommand]
    public void AddAxle()
    {
        if (!CanAddAxle)
        {
            return;
        }

        VehicleAxle[] axles = _file.Wheels.Axles;
        VehicleAxle axle = axles[axles.Length - 1];
        axle.Z -= (_file.Wheels.Radius * 2) + 0.1f;
        axle.Steer = 0;
        Array.Resize(ref axles, axles.Length + 1);
        axles[axles.Length - 1] = axle;
        _file.Wheels.Axles = axles;
        Keep();
        Choose(VehicleHandle.GetAxleId(axles.Length - 1));
    }

    /// <summary>Adds a seat beside the last one, or behind it where that is taken.</summary>
    [RelayCommand]
    public void AddSeat()
    {
        if (!CanAddSeat)
        {
            return;
        }

        VehicleSeat[] seats = _file.Seats;
        VehicleSeat seat = new VehicleSeat();
        seat.Parameter = "Sitting";
        seat.Door = string.Empty;
        seat.Sit = new Vector3(0, 0.3f, 0);
        seat.Stand = new Vector3((VehicleReshape.GetWidth(_file) / 2) + SeatWidth, 0, 0);
        if (seats.Length > 0)
        {
            seat.Sit = seats[seats.Length - 1].Sit - new Vector3(0, 0, SeatWidth);
            seat.Stand.Z = seat.Sit.Z;
        }

        int number = seats.Length + 1;
        seat.Id = "Seat." + number;
        while (_file.FindSeat(seat.Id) >= 0)
        {
            number++;
            seat.Id = "Seat." + number;
        }

        Array.Resize(ref seats, seats.Length + 1);
        seats[seats.Length - 1] = seat;
        _file.Seats = seats;
        Keep();
        Choose(VehicleHandle.GetSeatId(in seat));
    }

    /// <summary>Takes out what is chosen: a part, a seat, or an axle of more than two.</summary>
    [RelayCommand]
    public void Remove()
    {
        if (!CanRemove)
        {
            return;
        }

        int axle = FindAxle();
        int seat = FindSeat();
        int part = _file.FindPart(ChosenId);
        if (axle >= 0)
        {
            _file.Wheels.Axles = Without(_file.Wheels.Axles, axle);
        }
        else if (seat >= 0)
        {
            _file.Seats = Without(_file.Seats, seat);
        }
        else
        {
            _file.Parts = Without(_file.Parts, part);
        }

        Part = null;
        Keep();
    }

    private static T[] Without<T>(T[] items, int index)
    {
        List<T> kept = new List<T>(items);
        kept.RemoveAt(index);
        return kept.ToArray();
    }

    private static string GetIcon(in VehiclePart part)
    {
        if (part.Move.Type == VehicleMoveType.Door)
        {
            return nameof(LucideIcons.Door);
        }

        if (part.Move.Type == VehicleMoveType.Steer)
        {
            return nameof(LucideIcons.Turntable);
        }

        return nameof(LucideIcons.Cube);
    }

    // "door.1L" is told as "Door 1L", "bumper.front" as "Bumper front".
    private static string GetName(string id)
    {
        string spaced = id.Replace('.', ' ');
        if (spaced.Length == 0)
        {
            return spaced;
        }

        return char.ToUpperInvariant(spaced[0]) + spaced.Substring(1);
    }

    private static string GetAxleName(int axle, int count)
    {
        if (axle == 0)
        {
            return "Front axle";
        }

        if (axle == count - 1)
        {
            return "Rear axle";
        }

        return "Axle " + (axle + 1);
    }

    private void ListParts()
    {
        List<CreationPart> parts = new List<CreationPart>();
        List<string> doors = new List<string>();
        doors.Add(NoDoor);
        for (int i = 0; i < _file.Parts.Length; i++)
        {
            VehiclePart part = _file.Parts[i];
            string note = string.Empty;
            if (part.Detaches)
            {
                note = "comes off";
            }

            // The first is the body, and the rest is on it.
            int depth = Math.Min(i, 1);
            string name = GetName(part.Id);
            string icon = GetIcon(in part);
            CreationPart row = new CreationPart(part.Id, name, icon, note, depth);
            parts.Add(row);
            if (part.Move.Type == VehicleMoveType.Door)
            {
                doors.Add(name);
            }
        }

        VehicleAxle[] axles = _file.Wheels.Axles;
        for (int i = 0; i < axles.Length; i++)
        {
            string note = string.Empty;
            if (axles[i].Driven)
            {
                note = "driven";
            }

            string id = VehicleHandle.GetAxleId(i);
            string name = GetAxleName(i, axles.Length);
            CreationPart row = new CreationPart(id, name, nameof(LucideIcons.Target), note, 0);
            parts.Add(row);
        }

        for (int i = 0; i < _file.Seats.Length; i++)
        {
            string note = string.Empty;
            if (_file.Seats[i].Drives)
            {
                note = "drives";
            }

            string id = VehicleHandle.GetSeatId(in _file.Seats[i]);
            string name = GetName(_file.Seats[i].Id);
            CreationPart row = new CreationPart(id, name, nameof(LucideIcons.Person), note, 0);
            parts.Add(row);
        }

        CreationPart mass = new CreationPart(VehicleHandle.MassId, "Centre of mass", nameof(LucideIcons.Center), string.Empty, 0);
        parts.Add(mass);
        Doors = doors;
        if (!IsSame(parts))
        {
            string chosen = ChosenId;
            Parts = parts;
            Choose(chosen);
        }
    }

    // A list that says the same is kept, so a drag does not build the outliner's rows again each frame.
    private bool IsSame(List<CreationPart> parts)
    {
        if (parts.Count != Parts.Count)
        {
            return false;
        }

        for (int i = 0; i < parts.Count; i++)
        {
            if (parts[i].Id != Parts[i].Id || parts[i].Note != Parts[i].Note || parts[i].Name != Parts[i].Name)
            {
                return false;
            }
        }

        return true;
    }

    private int FindAxle()
    {
        for (int i = 0; i < _file.Wheels.Axles.Length; i++)
        {
            if (ChosenId == VehicleHandle.GetAxleId(i))
            {
                return i;
            }
        }

        return -1;
    }

    private int FindSeat()
    {
        for (int i = 0; i < _file.Seats.Length; i++)
        {
            if (ChosenId == VehicleHandle.GetSeatId(in _file.Seats[i]))
            {
                return i;
            }
        }

        return -1;
    }

    private VehicleSeat GetSeat()
    {
        int seat = FindSeat();
        if (seat < 0)
        {
            return default;
        }

        return _file.Seats[seat];
    }

    private void MoveSeat(Vector3 way)
    {
        int seat = FindSeat();
        if (seat < 0)
        {
            return;
        }

        _file.Seats[seat].Sit += way;
        _file.Seats[seat].Stand.Z += way.Z;
        Keep();
    }
}
