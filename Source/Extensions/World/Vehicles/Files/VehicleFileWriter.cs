using System;
using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Reading;

namespace Straylight.Extensions.Vehicles.Files;

/// <summary>Writes a <c>.slvehicle</c> as <see cref="VehicleFileReader"/> reads it: every number, and a switch or a text only where it says something.</summary>
internal static class VehicleFileWriter
{
    private static readonly string[] MoveNames = new string[] { "", "door", "steer", "wiper", "oar" };
    private static readonly string[] LampNames = new string[] { "", "head", "tail", "indicator" };

    public static void Write(Utf8JsonWriter writer, VehicleFile file)
    {
        writer.WriteStartObject();
        writer.WriteNumber("mass"u8, file.Mass);
        FieldWriter.Vector(writer, "centerOfMass"u8, file.CenterOfMass);
        writer.WriteStartObject("materials"u8);
        for (int i = 0; i < file.Materials.Length; i++)
        {
            VehicleMaterial material = file.Materials[i];
            writer.WriteStartObject(material.Name);
            writer.WriteString("file"u8, material.File);
            WriteText(writer, "dented"u8, material.Dented);
            WriteText(writer, "lit"u8, material.Lit);
            WriteText(writer, "bright"u8, material.Bright);
            writer.WriteEndObject();
        }

        writer.WriteEndObject();
        WritePieces(writer, "hull"u8, file.Hull);
        writer.WriteStartArray("parts"u8);
        for (int i = 0; i < file.Parts.Length; i++)
        {
            WritePart(writer, in file.Parts[i]);
        }

        writer.WriteEndArray();
        WriteWheels(writer, file.Wheels);
        WriteDrive(writer, file.Drive);
        if (file.Boat is not null)
        {
            WriteBoat(writer, file.Boat);
        }

        writer.WriteStartArray("seats"u8);
        for (int i = 0; i < file.Seats.Length; i++)
        {
            WriteSeat(writer, in file.Seats[i]);
        }

        writer.WriteEndArray();
        writer.WriteStartObject("helpers"u8);
        for (int i = 0; i < file.Helpers.Length; i++)
        {
            WriteHelper(writer, in file.Helpers[i]);
        }

        writer.WriteEndObject();
        writer.WriteStartObject("damage"u8);
        writer.WriteNumber("dentSpeed"u8, file.Damage.DentSpeed);
        writer.WriteNumber("wreckSpeed"u8, file.Damage.WreckSpeed);
        WriteSwitch(writer, "breaksDown"u8, file.Damage.BreaksDown);
        writer.WriteEndObject();
        WriteSounds(writer, file.Sounds);
        writer.WriteEndObject();
    }

    private static void WriteSounds(Utf8JsonWriter writer, VehicleSounds sounds)
    {
        writer.WriteStartObject("sounds"u8);
        WriteText(writer, "idle"u8, sounds.Idle);
        WriteText(writer, "running"u8, sounds.Running);
        writer.WriteNumber("idleRpm"u8, sounds.IdleRpm);
        writer.WriteNumber("runningRpm"u8, sounds.RunningRpm);
        writer.WriteNumber("gears"u8, sounds.Gears);
        WriteText(writer, "tyres"u8, sounds.Tyres);
        WriteText(writer, "skid"u8, sounds.Skid);
        WriteText(writer, "wind"u8, sounds.Wind);
        WriteText(writer, "start"u8, sounds.Start);
        WriteText(writer, "stop"u8, sounds.Stop);
        WriteText(writer, "horn"u8, sounds.Horn);
        WriteText(writer, "door"u8, sounds.Door);
        WriteText(writer, "knock"u8, sounds.Knock);
        WriteText(writer, "crash"u8, sounds.Crash);
        WriteText(writer, "stroke"u8, sounds.Stroke);
        writer.WriteEndObject();
    }

    private static void WritePart(Utf8JsonWriter writer, in VehiclePart part)
    {
        writer.WriteStartObject();
        writer.WriteString("id"u8, part.Id);
        WriteSwitch(writer, "detaches"u8, part.Detaches);
        if (part.Move.Type != VehicleMoveType.None)
        {
            writer.WriteStartObject("moves"u8);
            writer.WriteString("by"u8, MoveNames[(int)part.Move.Type]);
            FieldWriter.Vector(writer, "pivot"u8, part.Move.Pivot);
            FieldWriter.Vector(writer, "axis"u8, part.Move.Axis);
            writer.WriteNumber("angle"u8, part.Move.Angle);
            writer.WriteEndObject();
        }

        WritePieces(writer, "pieces"u8, part.Pieces);
        writer.WriteEndObject();
    }

    private static void WritePieces(Utf8JsonWriter writer, ReadOnlySpan<byte> name, VehiclePiece[] pieces)
    {
        writer.WriteStartArray(name);
        for (int i = 0; i < pieces.Length; i++)
        {
            WritePiece(writer, in pieces[i]);
        }

        writer.WriteEndArray();
    }

    private static void WritePiece(Utf8JsonWriter writer, in VehiclePiece piece)
    {
        writer.WriteStartObject();
        switch (piece.Type)
        {
            case VehiclePieceType.Box:
                FieldWriter.Vector(writer, "box"u8, piece.Size);
                break;
            case VehiclePieceType.Cylinder:
                FieldWriter.Vector(writer, "cylinder"u8, piece.Size);
                WriteNumber(writer, "hole"u8, piece.Hole);
                break;
            default:
                WritePoints(writer, "profile"u8, piece.Outline);
                WriteWidth(writer, piece.Width);
                WriteNumber(writer, "lean"u8, piece.Lean);
                break;
        }

        WriteNumber(writer, "bevel"u8, piece.Bevel);
        if (piece.Position != Vector3.Zero)
        {
            FieldWriter.Vector(writer, "position"u8, piece.Position);
        }

        if (piece.Rotation != Quaternion.Identity)
        {
            WriteRotation(writer, piece.Rotation);
        }

        WriteText(writer, "material"u8, piece.Material);
        WriteText(writer, "lamp"u8, LampNames[(int)piece.Lamp]);
        WriteSwitch(writer, "mirror"u8, piece.Mirror);
        writer.WriteEndObject();
    }

    // With as many digits as reading it again, which makes its length one, leaves as they are.
    private static void WriteRotation(Utf8JsonWriter writer, Quaternion rotation)
    {
        Quaternion rounded = Quaternion.Identity;
        rounded.X = MathF.Round(rotation.X, 6);
        rounded.Y = MathF.Round(rotation.Y, 6);
        rounded.Z = MathF.Round(rotation.Z, 6);
        rounded.W = MathF.Round(rotation.W, 6);
        FieldWriter.Rotation(writer, "rotation"u8, rounded);
    }

    private static void WriteWidth(Utf8JsonWriter writer, Vector2 width)
    {
        if (width.X == width.Y)
        {
            writer.WriteNumber("width"u8, width.X);
            return;
        }

        writer.WriteStartArray("width"u8);
        writer.WriteNumberValue(width.X);
        writer.WriteNumberValue(width.Y);
        writer.WriteEndArray();
    }

    private static void WriteWheels(Utf8JsonWriter writer, VehicleWheels wheels)
    {
        writer.WriteStartObject("wheels"u8);
        writer.WriteNumber("radius"u8, wheels.Radius);
        writer.WriteNumber("width"u8, wheels.Width);
        writer.WriteNumber("inertia"u8, wheels.Inertia);
        writer.WriteNumber("wade"u8, wheels.Wade);
        WritePieces(writer, "pieces"u8, wheels.Pieces);
        writer.WriteStartArray("axles"u8);
        for (int i = 0; i < wheels.Axles.Length; i++)
        {
            VehicleAxle axle = wheels.Axles[i];
            writer.WriteStartObject();
            writer.WriteNumber("z"u8, axle.Z);
            writer.WriteNumber("halfTrack"u8, axle.HalfTrack);
            writer.WriteNumber("steer"u8, axle.Steer);
            WriteSwitch(writer, "driven"u8, axle.Driven);
            writer.WriteNumber("brake"u8, axle.Brake);
            writer.WriteNumber("handBrake"u8, axle.HandBrake);
            writer.WriteNumber("travel"u8, axle.Travel);
            writer.WriteNumber("frequency"u8, axle.Frequency);
            writer.WriteNumber("damping"u8, axle.Damping);
            WriteNumber(writer, "caster"u8, axle.Caster);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static void WriteBoat(Utf8JsonWriter writer, VehicleBoat boat)
    {
        writer.WriteStartObject("boat"u8);
        writer.WriteNumber("thrust"u8, boat.Thrust);
        writer.WriteNumber("reverseThrust"u8, boat.ReverseThrust);
        writer.WriteNumber("rudder"u8, boat.Rudder);
        FieldWriter.Vector(writer, "propeller"u8, boat.Propeller);
        writer.WriteNumber("strokeSeconds"u8, boat.StrokeSeconds);
        writer.WriteNumber("buoyancy"u8, boat.Buoyancy);
        writer.WriteNumber("linearDrag"u8, boat.LinearDrag);
        writer.WriteNumber("angularDrag"u8, boat.AngularDrag);
        writer.WriteNumber("wake"u8, boat.Wake);
        writer.WriteEndObject();
    }

    private static void WriteDrive(Utf8JsonWriter writer, VehicleDrive drive)
    {
        writer.WriteStartObject("drive"u8);
        writer.WriteNumber("torque"u8, drive.Torque);
        writer.WriteNumber("idle"u8, drive.Idle);
        writer.WriteNumber("redline"u8, drive.Redline);
        if (drive.Curve.Length > 0)
        {
            WritePoints(writer, "curve"u8, drive.Curve);
        }

        writer.WriteNumber("topSpeed"u8, drive.TopSpeed);
        writer.WriteNumber("reverseSpeed"u8, drive.ReverseSpeed);
        writer.WriteNumber("grip"u8, drive.Grip);
        writer.WriteNumber("slideGrip"u8, drive.SlideGrip);
        writer.WriteNumber("antiRoll"u8, drive.AntiRoll);
        WriteNumber(writer, "lean"u8, drive.Lean);
        writer.WriteNumber("steerSpeed"u8, drive.SteerSpeed);
        writer.WriteNumber("steerSeconds"u8, drive.SteerSeconds);
        writer.WriteNumber("engineBrake"u8, drive.EngineBrake);
        writer.WriteEndObject();
    }

    private static void WriteSeat(Utf8JsonWriter writer, in VehicleSeat seat)
    {
        writer.WriteStartObject();
        writer.WriteString("id"u8, seat.Id);
        WriteSwitch(writer, "drives"u8, seat.Drives);
        FieldWriter.Vector(writer, "sit"u8, seat.Sit);
        WriteNumber(writer, "facing"u8, seat.Facing);
        WriteText(writer, "door"u8, seat.Door);
        FieldWriter.Vector(writer, "stand"u8, seat.Stand);
        WriteNumber(writer, "lean"u8, seat.Lean);
        WriteNumber(writer, "roof"u8, seat.Roof);
        if (seat.HasFeet)
        {
            WritePair(writer, "feet"u8, seat.LeftFoot, seat.RightFoot);
        }

        if (seat.HasHands)
        {
            WritePair(writer, "hands"u8, seat.LeftHand, seat.RightHand);
        }

        writer.WriteString("parameter"u8, seat.Parameter);
        WriteSwitch(writer, "hidden"u8, seat.Hidden);
        writer.WriteEndObject();
    }

    private static void WritePair(Utf8JsonWriter writer, ReadOnlySpan<byte> key, Vector3 left, Vector3 right)
    {
        writer.WriteStartArray(key);
        WriteNumbers(writer, left);
        WriteNumbers(writer, right);
        writer.WriteEndArray();
    }

    private static void WriteHelper(Utf8JsonWriter writer, in VehicleHelper helper)
    {
        writer.WriteStartArray(helper.Name);
        writer.WriteNumberValue(helper.Position.X);
        writer.WriteNumberValue(helper.Position.Y);
        writer.WriteNumberValue(helper.Position.Z);
        if (helper.Yaw != 0)
        {
            writer.WriteNumberValue(helper.Yaw);
        }

        writer.WriteEndArray();
    }

    private static void WriteNumbers(Utf8JsonWriter writer, Vector3 value)
    {
        writer.WriteStartArray();
        writer.WriteNumberValue(value.X);
        writer.WriteNumberValue(value.Y);
        writer.WriteNumberValue(value.Z);
        writer.WriteEndArray();
    }

    private static void WritePoints(Utf8JsonWriter writer, ReadOnlySpan<byte> name, Vector2[] points)
    {
        writer.WriteStartArray(name);
        for (int i = 0; i < points.Length; i++)
        {
            writer.WriteStartArray();
            writer.WriteNumberValue(points[i].X);
            writer.WriteNumberValue(points[i].Y);
            writer.WriteEndArray();
        }

        writer.WriteEndArray();
    }

    private static void WriteNumber(Utf8JsonWriter writer, ReadOnlySpan<byte> name, float value)
    {
        if (value != 0)
        {
            writer.WriteNumber(name, value);
        }
    }

    private static void WriteText(Utf8JsonWriter writer, ReadOnlySpan<byte> name, string value)
    {
        if (value.Length > 0)
        {
            writer.WriteString(name, value);
        }
    }

    private static void WriteSwitch(Utf8JsonWriter writer, ReadOnlySpan<byte> name, bool value)
    {
        if (value)
        {
            writer.WriteBoolean(name, true);
        }
    }
}
