using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Props.Files;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Looks;
using Straylight.Framework.Physics;
using Straylight.Framework.Physics.Layers;

namespace Straylight.Extensions.Props.Breaking;

/// <summary>
/// What breaking and burning leave on still ground: dust, splinters, soot. Each is an entity with one flat mesh that all share, laid
/// just over the ground; the oldest is taken for a new one.
/// </summary>
internal sealed class PropMarks
{
    public const int Most = 64;

    // In metres: how far under a prop its ground may be, how high over it a mark lies, and how much higher every next one, so that two never fight.
    private const float Reach = 1.5f;
    private const float Over = 0.004f;
    private const float Apart = 0.0002f;

    private readonly Game _game;
    private readonly Entity[] _marks = new Entity[Most];
    private readonly Dictionary<string, Material[]> _materials = new Dictionary<string, Material[]>(StringComparer.Ordinal);
    private readonly Random _random = new Random(3);
    private Mesh? _mesh;
    private int _next;

    public PropMarks(Game game)
    {
        _game = game;
    }

    public void Add(PropFile file, string material, Vector3 over, float size)
    {
        if (!file.Marks || material.Length == 0 || _game.Graphics is null)
        {
            return;
        }

        Material[] looks = FindLooks(material);
        Ray down = new Ray(over + new Vector3(0, 0.3f, 0), -Vector3.UnitY);
        RayHit hit;
        LayerMask still = LayerMask.Of(PhysicsLayerType.Static);
        if (looks.Length == 0 || !_game.Physics.Raycast(in down, Reach, still, out hit) || hit.Normal.Y < 0.5f)
        {
            return;
        }

        Vector3 side = Vector3.Normalize(Vector3.Cross(hit.Normal, Vector3.UnitZ));
        Vector3 ahead = Vector3.Cross(side, hit.Normal);
        Matrix4x4 turned = new Matrix4x4(side.X, side.Y, side.Z, 0, hit.Normal.X, hit.Normal.Y, hit.Normal.Z, 0, ahead.X, ahead.Y, ahead.Z, 0, 0, 0, 0, 1);
        Quaternion lies = Quaternion.CreateFromRotationMatrix(turned);
        Quaternion spun = Quaternion.CreateFromAxisAngle(Vector3.UnitY, _random.NextSingle() * MathF.Tau);
        Transform place = Transform.Identity;
        place.Position = hit.Point + (hit.Normal * (Over + (_next * Apart)));
        place.Rotation = lies * spun;
        place.Scale = new Vector3(size, 1, size);
        Entity mark = _marks[_next];
        if (mark.IsNone || !_game.Entities.IsAlive(mark))
        {
            mark = _game.Entities.Create();
            _game.Transforms.Add(mark, in place, Entity.None);
            _marks[_next] = mark;
        }
        else
        {
            _game.Graphics.Meshes.Remove(mark);
            _game.Transforms.SetLocal(mark, in place);
        }

        Mesh mesh = GetMesh();
        _game.Graphics.Meshes.AddOwned(mark, mesh, looks, MeshFlags.None);
        _next = (_next + 1) % Most;
    }

    public void Clear()
    {
        for (int i = 0; i < _marks.Length; i++)
        {
            if (!_marks[i].IsNone && _game.Entities.IsAlive(_marks[i]))
            {
                _game.Graphics!.Meshes.Remove(_marks[i]);
                _game.Entities.Destroy(_marks[i]);
            }

            _marks[i] = Entity.None;
        }

        _mesh?.Dispose();
        _mesh = null;
    }

    private Material[] FindLooks(string path)
    {
        Material[]? looks;
        if (_materials.TryGetValue(path, out looks))
        {
            return looks;
        }

        Material? material;
        string? problem;
        looks = Array.Empty<Material>();
        if (_game.Engine.Resources.TryLoad<Material>(path, out material, out problem))
        {
            looks = new Material[] { material! };
        }

        _materials.Add(path, looks);
        return looks;
    }

    private Mesh GetMesh()
    {
        if (_mesh is not null)
        {
            return _mesh;
        }

        Vector3[] positions = new Vector3[]
        {
            new Vector3(0.5f, 0, -0.5f), new Vector3(-0.5f, 0, -0.5f), new Vector3(0.5f, 0, 0.5f), new Vector3(-0.5f, 0, 0.5f),
        };
        VertexAttributes[] attributes = new VertexAttributes[]
        {
            new VertexAttributes(Vector3.UnitY, new Vector2(1, 0)), new VertexAttributes(Vector3.UnitY, new Vector2(0, 0)),
            new VertexAttributes(Vector3.UnitY, new Vector2(1, 1)), new VertexAttributes(Vector3.UnitY, new Vector2(0, 1)),
        };
        uint[] indices = new uint[] { 0, 1, 2, 2, 1, 3 };
        MeshPart[] parts = new MeshPart[] { new MeshPart(0, indices.Length, 0, positions.Length) };
        MeshData data = new MeshData();
        data.Positions = positions;
        data.Attributes = attributes;
        data.Indices = indices;
        data.Parts = parts;
        _mesh = _game.Engine.Graphics!.Meshes.Add("Prop/Mark", in data);
        return _mesh;
    }
}
