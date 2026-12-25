using System;
using System.Numerics;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Props.Files;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Volumes;
using Straylight.Framework.Physics;
using Straylight.Framework.Physics.Layers;

namespace Straylight.Extensions.Props.Breaking;

/// <summary>
/// What breaking and burning leave on still ground: dust, splinters, soot. Each is an entity with a decal; the oldest is taken for a
/// new one, and each goes with the ground it lies on.
/// </summary>
internal sealed class PropMarks
{
    public const int Most = 64;

    // In metres: how far under a prop its ground may be, and how deep a mark shines, half of it over the ground.
    private const float Reach = 1.5f;
    private const float Depth = 0.3f;

    private readonly Game _game;
    private readonly Entity[] _marks = new Entity[Most];
    private readonly Entity[] _grounds = new Entity[Most];
    private readonly Random _random = new Random(3);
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

        Material? look;
        string? problem;
        if (!_game.Engine.Resources.TryLoad<Material>(material, out look, out problem))
        {
            return;
        }

        Ray down = new Ray(over + new Vector3(0, 0.3f, 0), -Vector3.UnitY);
        RayHit hit;
        LayerMask still = LayerMask.Of(PhysicsLayerType.Static);
        if (!_game.Physics.Raycast(in down, Reach, still, out hit) || hit.Normal.Y < 0.5f)
        {
            return;
        }

        Vector3 side = Vector3.Normalize(Vector3.Cross(hit.Normal, Vector3.UnitZ));
        Vector3 ahead = Vector3.Cross(hit.Normal, side);
        Matrix4x4 turned = new Matrix4x4(side.X, side.Y, side.Z, 0, ahead.X, ahead.Y, ahead.Z, 0, hit.Normal.X, hit.Normal.Y, hit.Normal.Z, 0, 0, 0, 0, 1);
        Quaternion lies = Quaternion.CreateFromRotationMatrix(turned);
        Quaternion spun = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, _random.NextSingle() * MathF.Tau);
        Transform place = Transform.Identity;
        place.Position = hit.Point;
        place.Rotation = lies * spun;
        if (IsThere(_next))
        {
            // Taken out, it is added as the newest, which lies on top.
            _game.Graphics.Decals.Remove(_marks[_next]);
            _game.Transforms.SetLocal(_marks[_next], in place);
        }
        else
        {
            _marks[_next] = _game.Entities.Create();
            _game.Transforms.Add(_marks[_next], in place, Entity.None);
        }

        DecalDescription decal = new DecalDescription(look, new Vector3(size, size, Depth));
        _game.Graphics.Decals.Add(_marks[_next], in decal);
        _grounds[_next] = hit.Entity;
        _next = (_next + 1) % Most;
    }

    /// <summary>At the frame's end: a mark goes with the ground it lies on.</summary>
    public void RemoveDestroyed()
    {
        for (int i = 0; i < _marks.Length; i++)
        {
            if (IsThere(i) && !_game.Entities.IsAlive(_grounds[i]))
            {
                _game.Entities.Destroy(_marks[i]);
            }
        }
    }

    public void Clear()
    {
        for (int i = 0; i < _marks.Length; i++)
        {
            if (IsThere(i))
            {
                _game.Entities.Destroy(_marks[i]);
            }
        }
    }

    private bool IsThere(int index)
    {
        return !_marks[index].IsNone && _game.Entities.IsAlive(_marks[index]);
    }
}
