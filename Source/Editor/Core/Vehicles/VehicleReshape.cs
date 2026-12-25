using System;
using System.Numerics;

using Straylight.Extensions.Vehicles.Files;

namespace Straylight.Editor.Core.Vehicles;

/// <summary>
/// Changes a vehicle's size with all that hangs on it: an axle moved stretches the body between the axles and carries what lies past
/// it along, larger wheels lift the body and open their arches, and a wider track widens everything, so its hull, doors, seats and
/// lamps stay where they belong.
/// </summary>
public static class VehicleReshape
{
    public const float LeastRadius = 0.15f;
    public const float MostRadius = 0.9f;
    public const float LeastWidth = 0.3f;
    public const float MostWidth = 4;

    // Shares of the wheel's radius from its axle: inside the first the body belongs to the wheel's arch and moves with it as one
    // piece; from there to the second it gives way less and less.
    private const float Arch = 1.3f;
    private const float Reach = 2.2f;

    /// <summary>Moves an axle along the vehicle, never through the next one.</summary>
    public static void MoveAxle(VehicleFile file, int axle, float z)
    {
        VehicleAxle[] axles = file.Wheels.Axles;
        float gap = (file.Wheels.Radius * 2) + 0.05f;
        if (axle > 0)
        {
            z = MathF.Min(z, axles[axle - 1].Z - gap);
        }

        if (axle + 1 < axles.Length)
        {
            z = MathF.Max(z, axles[axle + 1].Z + gap);
        }

        Change change = new Change(file);
        change.Shifts[axle] = z - axles[axle].Z;
        Apply(file, in change);
        axles[axle].Z = z;
    }

    /// <summary>Puts the first and the last axle so far apart about the middle between them; the ones between keep their share.</summary>
    public static void SetWheelbase(VehicleFile file, float wheelbase)
    {
        VehicleAxle[] axles = file.Wheels.Axles;
        float before = GetWheelbase(file);
        if (before <= 0)
        {
            return;
        }

        float least = ((file.Wheels.Radius * 2) + 0.05f) * (axles.Length - 1);
        float share = MathF.Max(wheelbase, least) / before;
        float middle = (axles[0].Z + axles[axles.Length - 1].Z) / 2;
        Change change = new Change(file);
        for (int i = 0; i < axles.Length; i++)
        {
            change.Shifts[i] = (axles[i].Z - middle) * (share - 1);
        }

        Apply(file, in change);
        for (int i = 0; i < axles.Length; i++)
        {
            axles[i].Z += change.Shifts[i];
        }
    }

    public static float GetWheelbase(VehicleFile file)
    {
        VehicleAxle[] axles = file.Wheels.Axles;
        if (axles.Length < 2)
        {
            return 0;
        }

        return axles[0].Z - axles[axles.Length - 1].Z;
    }

    /// <summary>Makes every wheel so large: its tyre and rim grow, the body rides as much higher and its arches open round it.</summary>
    public static void SetRadius(VehicleFile file, float radius)
    {
        VehicleWheels wheels = file.Wheels;
        radius = Math.Clamp(radius, LeastRadius, MostRadius);
        float share = radius / wheels.Radius;
        Change change = new Change(file);
        change.Lift = radius - wheels.Radius;
        Apply(file, in change);
        for (int i = 0; i < wheels.Pieces.Length; i++)
        {
            Grow(ref wheels.Pieces[i], share);
        }

        // A larger wheel needs more to be held as hard, and is heavier at its rim.
        for (int i = 0; i < wheels.Axles.Length; i++)
        {
            wheels.Axles[i].Brake *= share;
            wheels.Axles[i].HandBrake *= share;
        }

        wheels.Inertia *= share * share;
        wheels.Radius = radius;
    }

    /// <summary>Makes the vehicle so wide over its wheels, or a motorcycle over its hull, and all that is on it with it.</summary>
    public static void SetWidth(VehicleFile file, float width)
    {
        float before = GetWidth(file);
        if (before <= 0)
        {
            return;
        }

        Change change = new Change(file);
        change.Across = Math.Clamp(width, LeastWidth, MostWidth) / before;
        Apply(file, in change);
        VehicleAxle[] axles = file.Wheels.Axles;
        for (int i = 0; i < axles.Length; i++)
        {
            axles[i].HalfTrack *= change.Across;
        }
    }

    /// <summary>How wide its hull is.</summary>
    public static float GetWidth(VehicleFile file)
    {
        float widest = 0;
        for (int i = 0; i < file.Hull.Length; i++)
        {
            VehiclePiece piece = file.Hull[i];
            float half = GetWidth(in piece) / 2;
            widest = MathF.Max(widest, MathF.Abs(piece.Position.X) + half);
        }

        return widest * 2;
    }

    /// <summary>The vehicle from the side: how far back, low, forward and high its hull goes.</summary>
    public static void GetSide(VehicleFile file, out Vector2 low, out Vector2 high)
    {
        low = new Vector2(float.MaxValue);
        high = new Vector2(float.MinValue);
        Span<Vector2> outline = stackalloc Vector2[VehiclePiece.MostPoints];
        for (int i = 0; i < file.Hull.Length; i++)
        {
            int count = WriteOutline(in file.Hull[i], outline);
            for (int point = 0; point < count; point++)
            {
                low = Vector2.Min(low, outline[point]);
                high = Vector2.Max(high, outline[point]);
            }
        }

        if (file.Hull.Length == 0)
        {
            low = Vector2.Zero;
            high = Vector2.One;
        }
    }

    /// <summary>A piece from the side, forward and up; how many points it has.</summary>
    public static int WriteOutline(in VehiclePiece piece, Span<Vector2> outline)
    {
        int count = 4;
        if (piece.Type == VehiclePieceType.Profile)
        {
            count = Math.Min(piece.Outline.Length, outline.Length);
            for (int i = 0; i < count; i++)
            {
                outline[i] = piece.Outline[i];
            }
        }
        else if (piece.Type == VehiclePieceType.Cylinder)
        {
            count = 16;
            for (int i = 0; i < count; i++)
            {
                float angle = MathF.Tau * i / count;
                outline[i] = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * piece.Size.X;
            }
        }
        else
        {
            float half = piece.Size.Z / 2;
            outline[0] = new Vector2(-half, 0);
            outline[1] = new Vector2(half, 0);
            outline[2] = new Vector2(half, piece.Size.Y);
            outline[3] = new Vector2(-half, piece.Size.Y);
        }

        for (int i = 0; i < count; i++)
        {
            Vector3 point = new Vector3(0, outline[i].Y, outline[i].X);
            Vector3 turned = Vector3.Transform(point, piece.Rotation) + piece.Position;
            outline[i] = new Vector2(turned.Z, turned.Y);
        }

        return count;
    }

    /// <summary>How wide a piece is across the vehicle.</summary>
    public static float GetWidth(in VehiclePiece piece)
    {
        if (piece.Type == VehiclePieceType.Box)
        {
            return piece.Size.X;
        }

        if (piece.Type == VehiclePieceType.Cylinder)
        {
            return piece.Size.Y;
        }

        return MathF.Max(piece.Width.X, piece.Width.Y);
    }

    private static void Grow(ref VehiclePiece piece, float share)
    {
        piece.Position.Y *= share;
        piece.Position.Z *= share;
        if (piece.Type == VehiclePieceType.Cylinder)
        {
            piece.Size.X *= share;
            piece.Hole *= share;
            return;
        }

        piece.Size.Y *= share;
        piece.Size.Z *= share;
        for (int i = 0; i < piece.Outline.Length; i++)
        {
            piece.Outline[i] *= share;
        }
    }

    private static void Apply(VehicleFile file, in Change change)
    {
        float wider = GetWidth(file) / 2 * (change.Across - 1);
        ApplyTo(file.Hull, in change);
        for (int i = 0; i < file.Parts.Length; i++)
        {
            ApplyTo(file.Parts[i].Pieces, in change);
            file.Parts[i].Move.Pivot = change.Move(file.Parts[i].Move.Pivot);
        }

        for (int i = 0; i < file.Seats.Length; i++)
        {
            ref VehicleSeat seat = ref file.Seats[i];
            if (seat.Roof > 0)
            {
                Vector3 over = new Vector3(0, seat.Roof, seat.Sit.Z);
                seat.Roof = change.Move(over).Y;
            }

            seat.Sit = change.Move(seat.Sit);
            seat.LeftFoot = change.Move(seat.LeftFoot);
            seat.RightFoot = change.Move(seat.RightFoot);
            seat.LeftHand = change.Move(seat.LeftHand);
            seat.RightHand = change.Move(seat.RightHand);

            // One stands on the ground, as far from its side as before.
            float outside = seat.Stand.X;
            float ground = seat.Stand.Y;
            seat.Stand = change.Move(seat.Stand);
            seat.Stand.Y = ground;
            seat.Stand.X = outside + (wider * MathF.Sign(outside));
        }

        for (int i = 0; i < file.Helpers.Length; i++)
        {
            file.Helpers[i].Position = change.Move(file.Helpers[i].Position);
        }

        file.CenterOfMass = change.Move(file.CenterOfMass);
    }

    private static void ApplyTo(VehiclePiece[] pieces, in Change change)
    {
        for (int i = 0; i < pieces.Length; i++)
        {
            ref VehiclePiece piece = ref pieces[i];
            if (piece.Rotation != Quaternion.Identity || piece.Type == VehiclePieceType.Cylinder)
            {
                piece.Position = change.Move(piece.Position);
                continue;
            }

            if (piece.Type == VehiclePieceType.Box)
            {
                Vector3 half = new Vector3(0, 0, piece.Size.Z / 2);
                Vector3 rear = change.Move(piece.Position - half);
                Vector3 front = change.Move(piece.Position + half);
                piece.Position = (rear + front) / 2;
                piece.Size.Z = MathF.Max(front.Z - rear.Z, 0.001f);
                piece.Size.X *= change.Across;
                continue;
            }

            for (int point = 0; point < piece.Outline.Length; point++)
            {
                Vector2 at = piece.Outline[point];
                Vector3 before = new Vector3(0, piece.Position.Y + at.Y, piece.Position.Z + at.X);
                Vector3 after = change.Move(before);
                piece.Outline[point] = new Vector2(after.Z - piece.Position.Z, after.Y - piece.Position.Y);
            }

            piece.Width *= change.Across;
            piece.Lean *= change.Across;
            piece.Position.X *= change.Across;
        }
    }

    /// <summary>Where a change of the axles, the wheels and the width takes a point of the vehicle.</summary>
    private struct Change
    {
        /// <summary>How far each axle moves forward.</summary>
        public readonly float[] Shifts;

        /// <summary>How much larger the wheels' radius gets, and the body's height with it.</summary>
        public float Lift;

        public float Across;

        private readonly float[] _axles;
        private readonly float _radius;

        public Change(VehicleFile file)
        {
            VehicleAxle[] axles = file.Wheels.Axles;
            Shifts = new float[axles.Length];
            Lift = 0;
            Across = 1;
            _axles = new float[axles.Length];
            _radius = file.Wheels.Radius;
            for (int i = 0; i < axles.Length; i++)
            {
                _axles[i] = axles[i].Z;
            }
        }

        public readonly Vector3 Move(Vector3 point)
        {
            Vector2 side = new Vector2(point.Z, point.Y);
            if (Lift != 0)
            {
                side = OpenArches(side);
            }

            return new Vector3(point.X * Across, side.Y + Lift, side.X + GetShift(point.Z));
        }

        private readonly Vector2 OpenArches(Vector2 side)
        {
            float inner = Arch * _radius;
            float outer = Reach * _radius;
            for (int i = 0; i < _axles.Length; i++)
            {
                Vector2 axle = new Vector2(_axles[i], _radius);
                Vector2 away = side - axle;
                float distance = away.Length();
                if (distance >= outer || distance <= 0)
                {
                    continue;
                }

                float gives = Math.Clamp((outer - distance) / (outer - inner), 0, 1);
                float pushed = Lift * Arch * gives;
                if (distance < inner)
                {
                    pushed = Lift * distance / _radius;
                }

                return side + (away / distance * pushed);
            }

            return side;
        }

        private readonly float GetShift(float z)
        {
            float room = Arch * _radius;
            for (int i = 0; i + 1 < _axles.Length; i++)
            {
                float front = _axles[i] - room;
                float rear = _axles[i + 1] + room;
                if (front <= rear)
                {
                    front = _axles[i];
                    rear = _axles[i + 1];
                }

                if (z >= front)
                {
                    return Shifts[i];
                }

                if (z > rear)
                {
                    float share = (z - rear) / (front - rear);
                    return float.Lerp(Shifts[i + 1], Shifts[i], share);
                }
            }

            if (Shifts.Length == 0)
            {
                return 0;
            }

            return Shifts[Shifts.Length - 1];
        }
    }
}
