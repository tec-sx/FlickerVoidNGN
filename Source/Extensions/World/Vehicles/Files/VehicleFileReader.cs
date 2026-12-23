using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Reading;

namespace Straylight.Extensions.Vehicles.Files;

/// <summary>
/// Reads a <c>.slvehicle</c>. A wrong value is told and its default used, a number out of its range is held at the edge, and a list's
/// item that is nothing is left out; a file without a hull, or with neither an axle nor a <c>boat</c>, makes no vehicle.
/// </summary>
internal static class VehicleFileReader
{
    // How deep a vehicle wades whose file does not say.
    private const float WadeOfRadius = 1.6f;

    private static readonly string[] MoveNames = new string[] { "", "door", "steer", "wiper", "oar" };
    private static readonly string[] LampNames = new string[] { "", "head", "tail", "indicator" };

    public static VehicleFile? Read(JsonElement root, string path, List<string> problems)
    {
        VehicleFile file = new VehicleFile(path);
        FieldReader fields = FieldReader.ForFile(root, path, problems);
        file.Mass = fields.Number("mass"u8, 1000, 20, 60000);
        file.Materials = ReadMaterials(fields);
        file.Hull = ReadPieces(fields, "hull"u8, "hull piece", null, VehicleFile.MostHullPieces);
        file.Parts = ReadParts(fields, file);
        file.Wheels = ReadWheels(fields, file);
        file.Drive = ReadDrive(fields);
        file.Boat = ReadBoat(fields);
        file.Seats = ReadSeats(fields, file);
        file.Helpers = ReadHelpers(fields);
        file.Damage = ReadDamage(fields);
        file.Sounds = ReadSounds(fields, file.Drive);
        file.CenterOfMass = fields.Vector("centerOfMass"u8, new Vector3(0, file.Wheels.Radius, 0));
        fields.TellUnread();
        if (file.Hull.Length == 0)
        {
            fields.TellWhole("has no hull, so nothing can touch it and it is left out.");
            return null;
        }

        if (file.Boat is not null && file.Wheels.Axles.Length > 0)
        {
            fields.TellWhole("is a boat, which has no wheels, so its axles are left out.");
            file.Wheels.Axles = Array.Empty<VehicleAxle>();
        }

        if (file.Boat is null && file.Wheels.Axles.Length == 0)
        {
            fields.TellWhole("has no axles, so it stands on nothing and is left out.");
            return null;
        }

        bool leans = file.Boat is null && file.Drive.Lean > 0;
        if (leans && (file.Wheels.Axles.Length != 2 || file.Wheels.Count != 2))
        {
            fields.TellWhole("leans, which takes two axles of one wheel each, so it is left out.");
            return null;
        }

        return file;
    }

    private static VehicleMaterial[] ReadMaterials(FieldReader fields)
    {
        FieldReader all = fields.Inside("materials"u8);
        if (!all.IsObject)
        {
            return Array.Empty<VehicleMaterial>();
        }

        List<VehicleMaterial> materials = new List<VehicleMaterial>();
        foreach (JsonProperty property in all.Data.EnumerateObject())
        {
            FieldReader item = all.Over(property.Value, all.Where + " " + property.Name);
            if (!item.IsObject)
            {
                continue;
            }

            if (materials.Count == VehicleFile.MostMaterials)
            {
                all.TellWhole("are more than " + VehicleFile.MostMaterials + ", so the rest are left out.");
                break;
            }

            VehicleMaterial material = new VehicleMaterial();
            material.Name = property.Name;
            material.File = item.Text("file"u8, string.Empty);
            material.Dented = item.Text("dented"u8, string.Empty);
            material.Lit = item.Text("lit"u8, string.Empty);
            material.Bright = item.Text("bright"u8, string.Empty);
            materials.Add(material);
        }

        return materials.ToArray();
    }

    // Pieces of a part or a wheel name a material of the file; a hull's, given no file, take none.
    private static VehiclePiece[] ReadPieces(FieldReader fields, ReadOnlySpan<byte> name, string what, VehicleFile? file, int most)
    {
        JsonElement list;
        if (!fields.TryGetList(name, out list))
        {
            return Array.Empty<VehiclePiece>();
        }

        List<VehiclePiece> pieces = new List<VehiclePiece>();
        int number = 0;
        foreach (JsonElement data in list.EnumerateArray())
        {
            FieldReader item = fields.Over(data, fields.Where + "'s " + what + " " + number);
            number++;
            VehiclePiece piece;
            if (!item.IsObject || !TryReadPiece(item, out piece))
            {
                continue;
            }

            if (pieces.Count == most)
            {
                fields.Tell(name, "takes " + most + " pieces, so the rest are left out.");
                break;
            }

            if (file is not null)
            {
                piece.Material = item.Text("material"u8, string.Empty);
                if (file.FindMaterial(piece.Material) < 0)
                {
                    item.Tell("material"u8, "names no material of the file, so it is drawn with the default.");
                }

                piece.Lamp = (VehicleLampType)item.Word("lamp"u8, LampNames, 0);
            }

            pieces.Add(piece);
        }

        return pieces.ToArray();
    }

    private static bool TryReadPiece(FieldReader fields, out VehiclePiece piece)
    {
        piece = new VehiclePiece();
        piece.Outline = Array.Empty<Vector2>();
        piece.Material = string.Empty;
        Span<float> size = stackalloc float[3];
        JsonElement value;
        if (fields.TryGet("box"u8, out value))
        {
            piece.Type = VehiclePieceType.Box;
            if (!fields.Numbers("box"u8, size) || !IsWithin(size, 0.001f, 30))
            {
                fields.Tell("box"u8, "takes a width, a height and a length of 1 mm to 30 m, so the piece is left out.");
                return false;
            }
        }
        else if (fields.TryGet("cylinder"u8, out value))
        {
            piece.Type = VehiclePieceType.Cylinder;
            if (!fields.Numbers("cylinder"u8, size) || !IsWithin(size.Slice(0, 2), 0.001f, 30) || !(size[2] >= VehiclePiece.LeastPoints) || !(size[2] <= VehiclePiece.MostPoints))
            {
                fields.Tell("cylinder"u8, "takes a radius and a width of 1 mm to 30 m and 3 to 64 sides, so the piece is left out.");
                return false;
            }

            size[2] = MathF.Round(size[2]);
            piece.Hole = fields.Number("hole"u8, 0, 0, size[0] * 0.98f);
        }
        else if (fields.TryGetList("profile"u8, out value))
        {
            piece.Type = VehiclePieceType.Profile;
            Vector2[]? outline = ReadPoints(value);
            if (outline is null || outline.Length < VehiclePiece.LeastPoints || outline.Length > VehiclePiece.MostPoints || MathF.Abs(GetArea(outline)) < 1e-6f)
            {
                fields.Tell("profile"u8, "takes 3 to 64 points of two numbers round some ground, so the piece is left out.");
                return false;
            }

            piece.Outline = outline;
            piece.Width = ReadWidth(fields);
            piece.Lean = fields.Number("lean"u8, 0, -5, 5);
        }
        else
        {
            fields.TellWhole("has no box, cylinder or profile, so it is left out.");
            return false;
        }

        piece.Size = new Vector3(size[0], size[1], size[2]);
        piece.Bevel = fields.Number("bevel"u8, 0, 0, 1);
        piece.Position = fields.Vector("position"u8, Vector3.Zero);
        piece.Rotation = fields.Rotation("rotation"u8, Quaternion.Identity);
        piece.Mirror = fields.Switch("mirror"u8, false);
        return true;
    }

    // One number for a straight piece, or the widths of its lowest and its highest.
    private static Vector2 ReadWidth(FieldReader fields)
    {
        Vector2 width = new Vector2(1, 1);
        JsonElement value;
        if (!fields.TryGet("width"u8, out value))
        {
            fields.TellWhole("has no width, so it is 1 m wide.");
            return width;
        }

        if (value.ValueKind != JsonValueKind.Array)
        {
            float both = fields.Number("width"u8, 1, 0.001f, 30);
            return new Vector2(both, both);
        }

        Span<float> pair = stackalloc float[2];
        if (!fields.Numbers("width"u8, pair) || !IsWithin(pair, 0.001f, 30))
        {
            fields.Tell("width"u8, "takes one width or two of 1 mm to 30 m, so it is 1 m wide.");
            return width;
        }

        return new Vector2(pair[0], pair[1]);
    }

    private static Vector2[]? ReadPoints(JsonElement list)
    {
        Vector2[] points = new Vector2[list.GetArrayLength()];
        Span<float> pair = stackalloc float[2];
        int index = 0;
        foreach (JsonElement item in list.EnumerateArray())
        {
            if (!FieldReader.TryReadNumbers(item, pair))
            {
                return null;
            }

            points[index] = new Vector2(pair[0], pair[1]);
            index++;
        }

        return points;
    }

    private static VehiclePart[] ReadParts(FieldReader fields, VehicleFile file)
    {
        JsonElement list;
        if (!fields.TryGetList("parts"u8, out list))
        {
            return Array.Empty<VehiclePart>();
        }

        List<VehiclePart> parts = new List<VehiclePart>();
        int number = 0;
        foreach (JsonElement data in list.EnumerateArray())
        {
            FieldReader item = fields.Over(data, fields.Where + "'s part " + number);
            number++;
            if (!item.IsObject)
            {
                continue;
            }

            VehiclePart part = new VehiclePart();
            part.Id = item.Text("id"u8, string.Empty);
            if (part.Id.Length == 0 || IsTaken(parts, part.Id))
            {
                item.TellWhole("has no id of its own, so it is left out.");
                continue;
            }

            if (parts.Count == VehicleFile.MostParts)
            {
                fields.Tell("parts"u8, "takes " + VehicleFile.MostParts + " parts, so the rest are left out.");
                break;
            }

            part.Pieces = ReadPieces(item, "pieces"u8, "piece", file, VehicleFile.MostPieces);
            if (part.Pieces.Length == 0)
            {
                item.TellWhole("has no pieces, so it is left out.");
                continue;
            }

            part.Detaches = item.Switch("detaches"u8, false);
            part.Move = ReadMove(item);
            parts.Add(part);
        }

        return parts.ToArray();
    }

    private static bool IsTaken(List<VehiclePart> parts, string id)
    {
        for (int i = 0; i < parts.Count; i++)
        {
            if (string.Equals(parts[i].Id, id, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static VehicleMove ReadMove(FieldReader part)
    {
        VehicleMove move = new VehicleMove();
        FieldReader fields = part.Inside("moves"u8);
        if (!fields.IsObject)
        {
            return move;
        }

        move.Type = (VehicleMoveType)fields.Word("by"u8, MoveNames, 0);
        move.Pivot = fields.Vector("pivot"u8, Vector3.Zero);
        move.Axis = fields.Vector("axis"u8, Vector3.UnitY);
        move.Angle = fields.Number("angle"u8, 60, -180, 180);
        float length = move.Axis.Length();
        if (length < 1e-6f)
        {
            fields.Tell("axis"u8, "has no length, so it is upright.");
            move.Axis = Vector3.UnitY;
            length = 1;
        }

        move.Axis /= length;
        return move;
    }

    private static VehicleWheels ReadWheels(FieldReader root, VehicleFile file)
    {
        VehicleWheels wheels = new VehicleWheels();
        FieldReader fields = root.Inside("wheels"u8);
        wheels.Radius = fields.Number("radius"u8, 0.3f, 0.05f, 3);
        wheels.Width = fields.Number("width"u8, 0.2f, 0.02f, 2);
        wheels.Inertia = fields.Number("inertia"u8, 0.9f, 0.01f, 1000);
        wheels.Wade = fields.Number("wade"u8, wheels.Radius * WadeOfRadius, 0.05f, 5);
        wheels.Pieces = ReadPieces(fields, "pieces"u8, "piece", file, VehicleFile.MostPieces);
        JsonElement list;
        if (!fields.TryGetList("axles"u8, out list))
        {
            return wheels;
        }

        List<VehicleAxle> axles = new List<VehicleAxle>();
        foreach (JsonElement data in list.EnumerateArray())
        {
            FieldReader item = fields.Over(data, fields.Where + "' axle " + axles.Count);
            if (!item.IsObject)
            {
                continue;
            }

            if (axles.Count == VehicleWheels.MostAxles)
            {
                fields.Tell("axles"u8, "takes " + VehicleWheels.MostAxles + " axles, so the rest are left out.");
                break;
            }

            VehicleAxle axle = new VehicleAxle();
            axle.Z = item.Number("z"u8, 0, -30, 30);
            axle.HalfTrack = item.Number("halfTrack"u8, 0, 0, 10);
            axle.Steer = item.Number("steer"u8, 0, 0, 70);
            axle.Driven = item.Switch("driven"u8, false);
            axle.Brake = item.Number("brake"u8, 0, 0, 100000);
            axle.HandBrake = item.Number("handBrake"u8, 0, 0, 100000);
            axle.Travel = item.Number("travel"u8, 0.1f, 0.01f, 1);
            axle.Frequency = item.Number("frequency"u8, 1.6f, 0.3f, 10);
            axle.Damping = item.Number("damping"u8, 0.6f, 0.05f, 2);
            axle.Caster = item.Number("caster"u8, 0, 0, 60);
            axles.Add(axle);
        }

        wheels.Axles = axles.ToArray();
        return wheels;
    }

    private static VehicleBoat? ReadBoat(FieldReader root)
    {
        FieldReader fields = root.Inside("boat"u8);
        if (!fields.IsObject)
        {
            return null;
        }

        VehicleBoat boat = new VehicleBoat();
        boat.Thrust = fields.Number("thrust"u8, 3, 0, 40);
        boat.ReverseThrust = fields.Number("reverseThrust"u8, 1.5f, 0, 40);
        boat.Rudder = fields.Number("rudder"u8, 1, 0, 10);
        boat.Propeller = fields.Vector("propeller"u8, Vector3.Zero);
        boat.StrokeSeconds = fields.Number("strokeSeconds"u8, 0, 0, 6);
        boat.Buoyancy = fields.Number("buoyancy"u8, 3, 1.05f, 20);
        boat.LinearDrag = fields.Number("linearDrag"u8, 0.5f, 0, 10);
        boat.AngularDrag = fields.Number("angularDrag"u8, 0.7f, 0, 10);
        boat.Wake = fields.Number("wake"u8, 1, 0, 4);
        return boat;
    }

    private static VehicleDrive ReadDrive(FieldReader root)
    {
        VehicleDrive drive = new VehicleDrive();
        FieldReader fields = root.Inside("drive"u8);
        drive.Torque = fields.Number("torque"u8, 190, 0, 100000);
        drive.Idle = fields.Number("idle"u8, 900, 100, 10000);
        drive.Redline = fields.Number("redline"u8, 6000, drive.Idle + 100, 30000);
        drive.TopSpeed = fields.Number("topSpeed"u8, 25, 1, 100);
        drive.ReverseSpeed = fields.Number("reverseSpeed"u8, 7, 0.5f, 20);
        drive.Grip = fields.Number("grip"u8, 1, 0.1f, 3);
        drive.SlideGrip = fields.Number("slideGrip"u8, 0.83f, 0.1f, 1);
        drive.AntiRoll = fields.Number("antiRoll"u8, 0, 0, 100000);
        drive.Lean = fields.Number("lean"u8, 0, 0, 60);
        drive.SteerSpeed = fields.Number("steerSpeed"u8, 14, 2, 80);
        drive.SteerSeconds = fields.Number("steerSeconds"u8, 0.8f, 0.1f, 3);
        drive.EngineBrake = fields.Number("engineBrake"u8, 0.06f, 0, 0.5f);
        JsonElement list;
        if (fields.TryGetList("curve"u8, out list))
        {
            Vector2[]? points = ReadPoints(list);
            if (points is null || !IsCurve(points))
            {
                fields.Tell("curve"u8, "takes points of two numbers from 0 to 1, the first of each rising, so the pull is flat.");
            }
            else
            {
                drive.Curve = points;
            }
        }

        return drive;
    }

    private static bool IsCurve(Vector2[] points)
    {
        for (int i = 0; i < points.Length; i++)
        {
            Vector2 point = points[i];
            if (point.X < 0 || point.X > 1 || point.Y < 0 || point.Y > 1)
            {
                return false;
            }

            if (i > 0 && point.X <= points[i - 1].X)
            {
                return false;
            }
        }

        return points.Length > 0;
    }

    private static VehicleSeat[] ReadSeats(FieldReader fields, VehicleFile file)
    {
        JsonElement list;
        if (!fields.TryGetList("seats"u8, out list))
        {
            return Array.Empty<VehicleSeat>();
        }

        List<VehicleSeat> seats = new List<VehicleSeat>();
        bool driven = false;
        int number = 0;
        foreach (JsonElement data in list.EnumerateArray())
        {
            FieldReader item = fields.Over(data, fields.Where + "'s seat " + number);
            number++;
            if (!item.IsObject)
            {
                continue;
            }

            if (seats.Count == VehicleFile.MostSeats)
            {
                fields.Tell("seats"u8, "takes " + VehicleFile.MostSeats + " seats, so the rest are left out.");
                break;
            }

            VehicleSeat seat = new VehicleSeat();
            seat.Id = item.Text("id"u8, string.Empty);
            if (seat.Id.Length == 0)
            {
                item.TellWhole("has no id, so it is left out.");
                continue;
            }

            seat.Drives = item.Switch("drives"u8, false);
            if (seat.Drives && driven)
            {
                item.Tell("drives"u8, "is said of another seat already, so this one does not.");
                seat.Drives = false;
            }

            driven = driven || seat.Drives;
            seat.Sit = item.Vector("sit"u8, Vector3.Zero);
            seat.Facing = item.Number("facing"u8, 0, -180, 180);
            seat.Door = item.Text("door"u8, string.Empty);
            int door = file.FindPart(seat.Door);
            if (seat.Door.Length > 0 && (door < 0 || file.Parts[door].Move.Type != VehicleMoveType.Door))
            {
                item.Tell("door"u8, "names no part that moves by door, so the seat has none.");
                seat.Door = string.Empty;
            }

            seat.Stand = ReadStand(item, file, in seat);
            seat.Lean = item.Number("lean"u8, 0, -60, 60);
            seat.Roof = item.Number("roof"u8, 0, 0, 10);
            seat.HasFeet = TryReadPair(item, "feet"u8, out seat.LeftFoot, out seat.RightFoot);
            seat.HasHands = TryReadPair(item, "hands"u8, out seat.LeftHand, out seat.RightHand);
            seat.Parameter = item.Text("parameter"u8, "Sitting");
            seat.Hidden = item.Switch("hidden"u8, false);
            seats.Add(seat);
        }

        return seats.ToArray();
    }

    // Left out, one stands beside the seat, a step outside the wheels.
    private static Vector3 ReadStand(FieldReader fields, VehicleFile file, in VehicleSeat seat)
    {
        float side = 1;
        if (seat.Sit.X < 0)
        {
            side = -1;
        }

        float half = 0;
        for (int i = 0; i < file.Hull.Length; i++)
        {
            VehiclePiece piece = file.Hull[i];
            float width = MathF.Max(piece.Size.X, MathF.Max(piece.Width.X, piece.Width.Y));
            half = MathF.Max(half, MathF.Abs(piece.Position.X) + (width / 2));
        }

        Vector3 beside = new Vector3(side * (half + 0.6f), 0, seat.Sit.Z);
        return fields.Vector("stand"u8, beside);
    }

    private static bool TryReadPair(FieldReader fields, ReadOnlySpan<byte> key, out Vector3 left, out Vector3 right)
    {
        left = Vector3.Zero;
        right = Vector3.Zero;
        JsonElement list;
        if (!fields.TryGetList(key, out list))
        {
            return false;
        }

        Span<float> numbers = stackalloc float[6];
        int index = 0;
        foreach (JsonElement item in list.EnumerateArray())
        {
            if (index == 2 || !FieldReader.TryReadNumbers(item, numbers.Slice(index * 3, 3)))
            {
                index = 0;
                break;
            }

            index++;
        }

        if (index != 2)
        {
            fields.Tell(key, "takes two places of three numbers, the left one's and the right one's, so there are none.");
            return false;
        }

        left = new Vector3(numbers[0], numbers[1], numbers[2]);
        right = new Vector3(numbers[3], numbers[4], numbers[5]);
        return true;
    }

    private static VehicleHelper[] ReadHelpers(FieldReader fields)
    {
        FieldReader all = fields.Inside("helpers"u8);
        if (!all.IsObject)
        {
            return Array.Empty<VehicleHelper>();
        }

        List<VehicleHelper> helpers = new List<VehicleHelper>();
        Span<float> numbers = stackalloc float[4];
        foreach (JsonProperty property in all.Data.EnumerateObject())
        {
            numbers[3] = 0;
            if (!FieldReader.TryReadNumbers(property.Value, numbers) && !FieldReader.TryReadNumbers(property.Value, numbers.Slice(0, 3)))
            {
                all.TellWhole("' " + property.Name + " takes a place of three numbers, or four with its yaw, so it is left out.");
                continue;
            }

            if (helpers.Count == VehicleFile.MostHelpers)
            {
                all.TellWhole("are more than " + VehicleFile.MostHelpers + ", so the rest are left out.");
                break;
            }

            VehicleHelper helper = new VehicleHelper();
            helper.Name = property.Name;
            helper.Position = new Vector3(numbers[0], numbers[1], numbers[2]);
            helper.Yaw = numbers[3];
            helpers.Add(helper);
        }

        return helpers.ToArray();
    }

    private static VehicleDamage ReadDamage(FieldReader root)
    {
        VehicleDamage damage = new VehicleDamage();
        FieldReader fields = root.Inside("damage"u8);
        damage.DentSpeed = fields.Number("dentSpeed"u8, 4, 1, 30);
        damage.WreckSpeed = fields.Number("wreckSpeed"u8, 14, damage.DentSpeed + 1, 100);
        damage.BreaksDown = fields.Switch("breaksDown"u8, false);
        return damage;
    }

    private static VehicleSounds ReadSounds(FieldReader root, VehicleDrive drive)
    {
        VehicleSounds sounds = new VehicleSounds();
        FieldReader fields = root.Inside("sounds"u8);
        sounds.Idle = fields.Text("idle"u8, string.Empty);
        sounds.Running = fields.Text("running"u8, string.Empty);
        sounds.IdleRpm = fields.Number("idleRpm"u8, drive.Idle, 100, 10000);
        sounds.RunningRpm = fields.Number("runningRpm"u8, MathF.Max(drive.Redline / 2, sounds.IdleRpm + 1), sounds.IdleRpm + 1, 30000);
        sounds.Gears = fields.Int("gears"u8, 4, 1, 8);
        sounds.Tyres = fields.Text("tyres"u8, string.Empty);
        sounds.Skid = fields.Text("skid"u8, string.Empty);
        sounds.Wind = fields.Text("wind"u8, string.Empty);
        sounds.Start = fields.Text("start"u8, string.Empty);
        sounds.Stop = fields.Text("stop"u8, string.Empty);
        sounds.Horn = fields.Text("horn"u8, string.Empty);
        sounds.Door = fields.Text("door"u8, string.Empty);
        sounds.Knock = fields.Text("knock"u8, string.Empty);
        sounds.Crash = fields.Text("crash"u8, string.Empty);
        sounds.Stroke = fields.Text("stroke"u8, string.Empty);
        return sounds;
    }

    private static float GetArea(Vector2[] outline)
    {
        float area = 0;
        for (int i = 0; i < outline.Length; i++)
        {
            Vector2 point = outline[i];
            Vector2 next = outline[(i + 1) % outline.Length];
            area += (point.X * next.Y) - (next.X * point.Y);
        }

        return area / 2;
    }

    private static bool IsWithin(ReadOnlySpan<float> numbers, float least, float most)
    {
        for (int i = 0; i < numbers.Length; i++)
        {
            if (!(numbers[i] >= least) || !(numbers[i] <= most))
            {
                return false;
            }
        }

        return true;
    }
}
