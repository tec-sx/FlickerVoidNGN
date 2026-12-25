using System;
using System.Numerics;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Scene;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics;
using Straylight.Framework.Physics.Layers;
using Straylight.Framework.Physics.Wheels;

namespace Straylight.Extensions.Vehicles.Marks;

/// <summary>
/// The rubber that sliding wheels leave on still ground, but not those the engine spins: flat pieces laid one after another along a
/// wheel's way, the last of them drawn out as the wheel goes. The meshes are shared, so a mark costs an entity and no upload. The
/// oldest is taken for a new one.
/// </summary>
internal sealed class WheelMarks
{
    /// <summary>Pieces that lie about at most.</summary>
    public const int Most = 128;

    public const string MarkMaterial = VehiclesExtension.Folder + "Materials/Wheel Mark.slmat";

    // In metres a second: a wheel that slides slower than the first begins no mark, and slower than the second ends its own.
    private const float SlidesFrom = 4;
    private const float SlidesTo = 2;

    // In metres: how long a piece grows, how short one is not laid yet, how short one does not end by
    // turning, and how high over the ground it lies.
    private const float MostLength = 1.2f;
    private const float LeastLength = 0.12f;
    private const float LeastBent = 0.4f;
    private const float Over = 0.008f;

    // A piece ends where the way turned this much, 5 degrees, and the last of a mark ends once the ground is this wet.
    private const float StraightCosine = 0.9962f;
    private const float TooWet = 0.35f;

    // Of the ground's direction and the vehicle's up, 15 degrees: a wheel against a kerb touches its edge, where no mark can lie.
    private const float FlatCosine = 0.966f;

    private readonly Game _game;
    private readonly RenderManager? _graphics;
    private readonly Entity[] _pieces = new Entity[Most];
    private readonly Mesh?[] _meshes = new Mesh?[3];
    private readonly Material[] _materials;
    private int _next;

    public WheelMarks(Game game)
    {
        _game = game;
        _graphics = game.Graphics;
        _materials = Array.Empty<Material>();
        Material? material;
        string? problem;
        if (_graphics is not null && game.Engine.Resources.TryLoad<Material>(MarkMaterial, out material, out problem))
        {
            _materials = new Material[] { material! };
        }
    }

    /// <summary>Follows the wheels of a vehicle that moves.</summary>
    public void Follow(Vehicle vehicle, ReadOnlySpan<WheelState> wheels, float width, float rain)
    {
        if (_materials.Length == 0)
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
            Vector3 point = middle - (wheel.ContactNormal * (height - Over));
            if (!mark.IsLaid)
            {
                mark.IsLaid = true;
                mark.From = point;
                mark.Way = Vector3.Zero;
                mark.Count = 0;
                mark.Piece = Entity.None;
                continue;
            }

            Draw(ref mark, point, wheel.ContactNormal, width);
        }
    }

    /// <summary>The marks go with the last vehicle.</summary>
    public void Clear()
    {
        for (int i = 0; i < _pieces.Length; i++)
        {
            if (!_pieces[i].IsNone && _game.Entities.IsAlive(_pieces[i]))
            {
                _graphics!.Meshes.Remove(_pieces[i]);
                _game.Entities.Destroy(_pieces[i]);
            }

            _pieces[i] = Entity.None;
        }

        for (int i = 0; i < _meshes.Length; i++)
        {
            _meshes[i]?.Dispose();
            _meshes[i] = null;
        }
    }

    private void Draw(ref WheelMark mark, Vector3 point, Vector3 normal, float width)
    {
        Vector3 along = point - mark.From;
        float length = along.Length();
        if (length < LeastLength)
        {
            return;
        }

        Vector3 way = along / length;
        if (mark.Piece.IsNone)
        {
            mark.Way = way;
            int shape = 1;
            if (mark.Count == 0)
            {
                shape = 0;
            }

            mark.Piece = Take(shape);
            mark.Count++;
        }

        Lay(mark.Piece, mark.From, point, normal, width);
        bool isBent = length > LeastBent && Vector3.Dot(way, mark.Way) < StraightCosine;
        if (length > MostLength || isBent)
        {
            mark.From = point;
            mark.Piece = Entity.None;
        }
    }

    // The last piece fades out where the wheel took hold again.
    private void End(ref WheelMark mark)
    {
        if (mark.IsLaid && mark.Count > 1 && !mark.Piece.IsNone && _game.Entities.IsAlive(mark.Piece))
        {
            _graphics!.Meshes.SetMesh(mark.Piece, GetMesh(2));
        }

        mark.IsLaid = false;
        mark.Piece = Entity.None;
    }

    private void Lay(Entity piece, Vector3 from, Vector3 to, Vector3 normal, float width)
    {
        Vector3 ahead = to - from;
        float length = ahead.Length();
        ahead /= length;
        Vector3 left = Vector3.Normalize(Vector3.Cross(normal, ahead));
        Vector3 up = Vector3.Cross(ahead, left);
        Matrix4x4 turned = new Matrix4x4(left.X, left.Y, left.Z, 0, up.X, up.Y, up.Z, 0, ahead.X, ahead.Y, ahead.Z, 0, 0, 0, 0, 1);
        Transform place = Transform.Identity;
        place.Position = from;
        place.Rotation = Quaternion.CreateFromRotationMatrix(turned);
        place.Scale = new Vector3(width, 1, length);
        _game.Transforms.SetLocal(piece, in place);
    }

    private Entity Take(int shape)
    {
        Entity piece = _pieces[_next];
        Mesh mesh = GetMesh(shape);
        if (piece.IsNone || !_game.Entities.IsAlive(piece))
        {
            piece = _game.Entities.Create();
            _game.Transforms.Add(piece, in Transform.Identity, Entity.None);
            _pieces[_next] = piece;
            _graphics!.Meshes.AddOwned(piece, mesh, _materials, MeshFlags.None);
        }
        else
        {
            _graphics!.Meshes.SetMesh(piece, mesh);
        }

        _next = (_next + 1) % Most;
        return piece;
    }

    // A flat piece of one by one, its picture running from where it fades in to where it is whole, along the whole of it, or fading out.
    private Mesh GetMesh(int shape)
    {
        Mesh? mesh = _meshes[shape];
        if (mesh is not null)
        {
            return mesh;
        }

        float start = 0.5f;
        float end = 0.5f;
        if (shape == 0)
        {
            start = 0;
        }
        else if (shape == 2)
        {
            end = 1;
        }

        Vector3[] positions = new Vector3[]
        {
            new Vector3(0.5f, 0, 0), new Vector3(-0.5f, 0, 0), new Vector3(0.5f, 0, 1), new Vector3(-0.5f, 0, 1),
        };
        VertexAttributes[] attributes = new VertexAttributes[]
        {
            new VertexAttributes(Vector3.UnitY, new Vector2(start, 0)), new VertexAttributes(Vector3.UnitY, new Vector2(start, 1)),
            new VertexAttributes(Vector3.UnitY, new Vector2(end, 0)), new VertexAttributes(Vector3.UnitY, new Vector2(end, 1)),
        };
        uint[] indices = new uint[] { 0, 2, 1, 2, 3, 1 };
        MeshPart[] parts = new MeshPart[] { new MeshPart(0, indices.Length, 0, positions.Length) };
        MeshData data = new MeshData();
        data.Positions = positions;
        data.Attributes = attributes;
        data.Indices = indices;
        data.Parts = parts;
        mesh = _game.Engine.Graphics!.Meshes.Add("Vehicle/Mark/" + shape, in data);
        _meshes[shape] = mesh;
        return mesh;
    }

    private bool IsStill(Entity ground)
    {
        return !ground.IsNone && _game.Physics.HasBody(ground) && _game.Physics.GetLayer(ground) == PhysicsLayerType.Static;
    }
}
