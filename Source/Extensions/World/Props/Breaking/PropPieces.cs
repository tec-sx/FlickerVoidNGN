using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Extensions.Props.Making;
using Straylight.Extensions.Props.Matter;
using Straylight.Extensions.Props.Parts;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics.Bodies;
using Straylight.Framework.Physics.Layers;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Props.Breaking;

/// <summary>
/// The pieces of broken props: bodies that fall where the blow sends them and lie among the still things, in nobody's way. So many lie
/// about at most; past it the pieces of the prop that broke longest ago go.
/// </summary>
public sealed class PropPieces
{
    // How fast a piece leaves the point of the blow at most, and the share of the blow's speed it takes.
    private const float MostLeap = 2;
    private const float LeapShare = 0.5f;

    // In metres a second: the blow that broke one that lies broken from the start.
    private const float ScatterSpeed = 2.5f;

    // How wide what it leaves on the ground lies, by its half width.
    private const float MarkShare = 4;

    private readonly Game _game;
    private readonly PropTable _props;
    private readonly List<Entity> _broken = new List<Entity>();
    private readonly Random _random = new Random(2);

    internal PropPieces(Game game, PropTable props)
    {
        _game = game;
        _props = props;
    }

    /// <summary>How many lie about.</summary>
    public int Count { get; private set; }

    /// <summary>How fast it must meet something that does not give to break; 0 for one that never does.</summary>
    public float GetBreakSpeed(Entity prop)
    {
        PropModel model = _props.Get(prop).Model;
        if (model.File.Break is null)
        {
            return 0;
        }

        if (model.File.Break.Speed > 0)
        {
            return model.File.Break.Speed;
        }

        int matter = model.File.Matter;
        int[] parts = model.File.Break.Parts;
        if (parts.Length > 0 && model.File.Parts[parts[0]].Matter >= 0)
        {
            matter = model.File.Parts[parts[0]].Matter;
        }

        return _props.Matter.Get(matter).BreakSpeed;
    }

    /// <summary>The pieces of one prop, as their bodies lie.</summary>
    public ReadOnlySpan<Entity> Get(Entity prop)
    {
        return _props.Get(prop).Pieces;
    }

    /// <summary>Takes a broken prop's pieces away; it stays broken.</summary>
    public void Clear(Entity prop)
    {
        ref PropRow row = ref _props.Get(prop);
        Clear(ref row);
    }

    internal void Clear(ref PropRow row)
    {
        for (int i = 0; i < row.Pieces.Length; i++)
        {
            _props.DestroyOwn(row.Pieces[i]);
        }

        Count -= row.Pieces.Length;
        row.Pieces = Array.Empty<Entity>();
        _broken.Remove(row.Entity);
    }

    internal bool Break(Entity prop, Vector3 point, float speed, Entity by)
    {
        ref PropRow row = ref _props.Get(prop);
        if (row.Has(PropFlags.Broken) || row.Model.File.Break is null)
        {
            return false;
        }

        _props.Holds.Forget(prop);
        Vector3 velocity = _props.GetVelocity(prop);
        Vector3 turning = Vector3.Zero;
        if (velocity != Vector3.Zero)
        {
            turning = _game.Physics.GetAngularVelocity(prop);
        }

        Fall(ref row);
        Leap(in row, point, speed, velocity, turning);
        Vector3 middle = _game.Transforms.GetWorldPosition(prop);
        PropMatter matter = _props.GetMatter(prop);
        EffectList broke = row.Placed.Broke;
        float mass = row.Model.Mass;
        float width = MathF.Max(row.Model.Bounds.Extents.X, row.Model.Bounds.Extents.Z);
        _props.Contacts.HearBreak(prop, matter, point, mass, by);
        _props.Marks.Add(row.Model.File, matter.Mark, middle, MarkShare * width);
        _props.Tell(PropEventType.Broke, prop, by, -1, speed);
        RuleContext context = new RuleContext(by, prop, _game.Facts, _game.EntityTags, _game.Entities);
        broke.Apply(in context);
        return true;
    }

    /// <summary>One that is broken from the start: its pieces drop where it stood, with nothing told or heard.</summary>
    internal void Scatter(ref PropRow row)
    {
        Fall(ref row);
        row.IsUsed = false;
        Vector3 foot = _game.Transforms.GetWorldPosition(row.Entity);
        Leap(in row, foot, ScatterSpeed, Vector3.Zero, Vector3.Zero);
        float width = MathF.Max(row.Model.Bounds.Extents.X, row.Model.Bounds.Extents.Z);
        PropMatter matter = _props.GetMatter(row.Entity);
        _props.Marks.Add(row.Model.File, matter.Mark, foot, MarkShare * width);
    }

    // Its pieces go off from the point of the blow, each a little other than the next.
    private void Leap(in PropRow row, Vector3 point, float speed, Vector3 velocity, Vector3 turning)
    {
        Vector3 middle = _game.Transforms.GetWorldPosition(row.Entity);
        ModelGroup[] groups = row.Model.GetPieces();
        for (int i = 0; i < row.Pieces.Length; i++)
        {
            Vector3 at = _game.Transforms.GetWorldPosition(row.Pieces[i]);
            Vector3 away = at - point;
            float distance = away.Length();
            if (distance > 0.001f)
            {
                away /= distance;
            }

            float leap = MathF.Min(MostLeap, LeapShare * speed) * (0.5f + _random.NextSingle());
            Vector3 leaves = velocity + Vector3.Cross(turning, at - middle) + (away * leap);
            float size = MathF.Max(groups[i].Bounds.Extents.Length(), 0.05f);
            Vector3 spin = Vector3.Cross(Vector3.UnitY, away) * MathF.Min(leap / size, 8) * 0.5f;
            _game.Physics.SetVelocity(row.Pieces[i], leaves);
            _game.Physics.SetAngularVelocity(row.Pieces[i], spin);
        }
    }

    /// <summary>Lays it broken, its pieces where they were in it, with no blow and nothing told.</summary>
    internal void Fall(ref PropRow row)
    {
        PropRig? before = row.Rig;
        Matrix4x4 world = _game.Transforms.GetWorld(row.Entity);
        Quaternion rotation = _game.Transforms.GetWorldRotation(row.Entity);
        ModelGroup[] groups = row.Model.GetPieces();
        Entity[] pieces = new Entity[groups.Length];
        Transform[] places = new Transform[groups.Length];
        for (int i = 0; i < groups.Length; i++)
        {
            places[i] = Transform.Identity;
            places[i].Position = Vector3.Transform(groups[i].Origin, world);
            places[i].Rotation = rotation;
            int moving = -1;
            if (groups[i].Part >= 0 && before is not null)
            {
                moving = row.Model.FindGroup(groups[i].Part) - 1;
            }

            if (moving >= 0)
            {
                places[i].Position = _game.Transforms.GetWorldPosition(before!.Parts[moving]);
                places[i].Rotation = _game.Transforms.GetWorldRotation(before.Parts[moving]);
            }
        }

        _props.Unmake(ref row);
        row.Set(PropFlags.Broken, true);
        row.Set(PropFlags.On | PropFlags.Thrown, false);
        row.IsUsed = true;
        _props.MakeRest(ref row, before);
        for (int i = 0; i < groups.Length; i++)
        {
            pieces[i] = _props.MakePiece(in row, i, in places[i]);
            _props.Draw(in row, groups[i], pieces[i]);
            _props.AddBody(groups[i], pieces[i], true, PhysicsLayerType.Debris, false);
        }

        row.Pieces = pieces;
        Count += pieces.Length;
        _broken.Add(row.Entity);
        _props.Change();
        while (Count > _props.Options.MaxPieces && _broken.Count > 1)
        {
            Clear(_broken[0]);
        }
    }
}
