using System;
using System.Numerics;
using Straylight.Engine.Graphics.Materials;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics;
using Straylight.Framework.Graphics.Volumes;
using Straylight.Framework.Physics.Layers;
using Straylight.Framework.Physics.Wheels;

namespace Straylight.Extensions.Vehicles.Marks;

/// <summary>
/// The rubber that sliding wheels leave on still ground, but not those the engine spins: decals laid one after another along a wheel's
/// way, the last of them drawn out as the wheel goes. The oldest is taken for a new one, and each goes with the ground it lies on.
/// </summary>
internal sealed class WheelMarks
{
    /// <summary>Pieces that lie about at most.</summary>
    public const int Most = 128;

    public const string MarkMaterial = VehiclesExtension.Folder + "Materials/Wheel Mark.slmat";

    /// <summary>What a mark begins and ends with: whole at the left of its picture and gone at the right.</summary>
    public const string EndMaterial = VehiclesExtension.Folder + "Materials/Wheel Mark End.slmat";

    // In metres a second: a wheel that slides slower than the first begins no mark, and slower than the second ends its own.
    private const float SlidesFrom = 4;
    private const float SlidesTo = 2;

    // In metres: how long a piece grows, how short one is not laid yet, how short one does not end by turning, and how deep it
    // shines, half of it over the point the wheel touches at.
    private const float MostLength = 1.2f;
    private const float LeastLength = 0.12f;
    private const float LeastBent = 0.4f;
    private const float Depth = 0.2f;

    // A piece ends where the way turned this much, 5 degrees, and the last of a mark ends once the ground is this wet.
    private const float StraightCosine = 0.9962f;
    private const float TooWet = 0.35f;

    // Of the ground's direction and the vehicle's up, 15 degrees: a wheel against a kerb touches its edge, where no mark can lie.
    private const float FlatCosine = 0.966f;

    private readonly Game _game;
    private readonly RenderManager? _graphics;
    private readonly Material? _mark;
    private readonly Material? _end;
    private readonly Entity[] _pieces = new Entity[Most];
    private readonly Entity[] _grounds = new Entity[Most];
    private int _next;

    public WheelMarks(Game game)
    {
        _game = game;
        _graphics = game.Graphics;
        if (_graphics is not null)
        {
            string? problem;
            game.Engine.Resources.TryLoad<Material>(MarkMaterial, out _mark, out problem);
            game.Engine.Resources.TryLoad<Material>(EndMaterial, out _end, out problem);
        }
    }

    /// <summary>Follows the wheels of a vehicle that moves.</summary>
    public void Follow(Vehicle vehicle, ReadOnlySpan<WheelState> wheels, float width, float rain)
    {
        if (_mark is null || _end is null)
        {
            return;
        }

        ref readonly Matrix4x4 place = ref _game.Transforms.GetWorld(vehicle.Entity);
        Vector3 up = new Vector3(place.M21, place.M22, place.M23);
        for (int i = 0; i < vehicle.Marks.Length; i++)
        {
            ref WheelMark mark = ref vehicle.Marks[i];
            ref readonly WheelState wheel = ref wheels[i];
            float slip = MathF.Abs(wheel.SlipAcross);
            bool isSpun = wheel.SlipAlong * wheel.SpinSpeed > 0;
            if (!isSpun)
            {
                slip = MathF.Max(slip, MathF.Abs(wheel.SlipAlong));
            }

            float least = SlidesFrom;
            if (mark.IsLaid)
            {
                least = SlidesTo;
            }

            bool isFlat = Vector3.Dot(wheel.ContactNormal, up) > FlatCosine;
            bool marks = wheel.HasContact && isFlat && slip > least && rain < TooWet && IsStill(wheel.Ground);
            if (!marks)
            {
                End(ref mark);
                continue;
            }

            // Under the wheel's middle: the point it touches at jumps from one edge of the tyre to the other.
            Vector3 middle = Vector3.Transform(wheel.Position, place);
            float height = Vector3.Dot(middle - wheel.ContactPoint, wheel.ContactNormal);
            Vector3 point = middle - (wheel.ContactNormal * height);
            if (!mark.IsLaid)
            {
                mark = new WheelMark();
                mark.IsLaid = true;
                mark.From = point;
                continue;
            }

            Draw(ref mark, point, in wheel, width);
        }
    }

    /// <summary>At the frame's end: a mark goes with the ground it lies on.</summary>
    public void RemoveDestroyed()
    {
        for (int i = 0; i < _pieces.Length; i++)
        {
            if (IsThere(i) && !_game.Entities.IsAlive(_grounds[i]))
            {
                _game.Entities.Destroy(_pieces[i]);
            }
        }
    }

    /// <summary>The marks go with the last vehicle.</summary>
    public void Clear()
    {
        for (int i = 0; i < _pieces.Length; i++)
        {
            if (IsThere(i))
            {
                _game.Entities.Destroy(_pieces[i]);
            }
        }
    }

    private void Draw(ref WheelMark mark, Vector3 point, in WheelState wheel, float width)
    {
        Vector3 along = point - mark.From;
        float length = along.Length();
        if (length < LeastLength)
        {
            return;
        }

        Vector3 way = along / length;
        if (mark.Count == 0 || mark.IsDone || !IsThere(mark.Piece))
        {
            Material material = _mark!;
            if (mark.Count == 0)
            {
                material = _end!;
            }

            mark.Piece = Take(material, wheel.Ground);
            mark.Count++;
            mark.Way = way;
            mark.IsDone = false;
        }

        // The first comes up from where the wheel began to slide, so its picture lies the other way round.
        if (mark.Count == 1)
        {
            Lay(mark.Piece, point, mark.From, wheel.ContactNormal, width);
        }
        else
        {
            Lay(mark.Piece, mark.From, point, wheel.ContactNormal, width);
        }

        bool isBent = length > LeastBent && Vector3.Dot(way, mark.Way) < StraightCosine;
        if (length > MostLength || isBent)
        {
            mark.From = point;
            mark.IsDone = true;
        }
    }

    // The last piece goes out where the wheel took hold again; one that is the first too is cut in half, to come up and go out.
    private void End(ref WheelMark mark)
    {
        bool isSeen = mark.IsLaid && mark.Count > 0 && IsThere(mark.Piece);
        mark.IsLaid = false;
        if (!isSeen)
        {
            return;
        }

        if (mark.Count > 1)
        {
            Show(mark.Piece, _end!);
            return;
        }

        Transform place = _game.Transforms.GetLocal(_pieces[mark.Piece]);
        Vector3 normal = Vector3.Transform(Vector3.UnitZ, place.Rotation);
        Vector3 half = Vector3.Transform(Vector3.UnitX, place.Rotation) * (place.Scale.X * 0.5f);
        Lay(mark.Piece, place.Position, place.Position + half, normal, place.Scale.Y);
        int last = Take(_end!, _grounds[mark.Piece]);
        Lay(last, place.Position, place.Position - half, normal, place.Scale.Y);
    }

    // Lays a piece from the left of its picture to the right.
    private void Lay(int index, Vector3 left, Vector3 right, Vector3 normal, float width)
    {
        Vector3 along = right - left;
        float length = along.Length();
        along /= length;
        Vector3 across = Vector3.Normalize(Vector3.Cross(normal, along));
        Vector3 up = Vector3.Cross(along, across);
        Matrix4x4 turned = new Matrix4x4(along.X, along.Y, along.Z, 0, across.X, across.Y, across.Z, 0, up.X, up.Y, up.Z, 0, 0, 0, 0, 1);
        Transform place = Transform.Identity;
        place.Position = (left + right) * 0.5f;
        place.Rotation = Quaternion.CreateFromRotationMatrix(turned);
        place.Scale = new Vector3(length, width, Depth);
        _game.Transforms.SetLocal(_pieces[index], in place);
    }

    private int Take(Material material, Entity ground)
    {
        int index = _next;
        _next = (_next + 1) % Most;
        if (IsThere(index))
        {
            // Taken out, it is added as the newest, which lies on top.
            _graphics!.Decals.Remove(_pieces[index]);
        }
        else
        {
            _pieces[index] = _game.Entities.Create();
            _game.Transforms.Add(_pieces[index], in Transform.Identity, Entity.None);
        }

        _grounds[index] = ground;
        Show(index, material);
        return index;
    }

    private void Show(int index, Material material)
    {
        DecalDescription decal = new DecalDescription(material, Vector3.One);
        _graphics!.Decals.Add(_pieces[index], in decal);
    }

    private bool IsThere(int index)
    {
        return !_pieces[index].IsNone && _game.Entities.IsAlive(_pieces[index]);
    }

    private bool IsStill(Entity ground)
    {
        return !ground.IsNone && _game.Physics.HasBody(ground) && _game.Physics.GetLayer(ground) == PhysicsLayerType.Static;
    }
}
