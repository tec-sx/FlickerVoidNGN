using System;
using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Acts.Files;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Navigation.Ground;
using Straylight.Framework.Physics;
using Straylight.Framework.Physics.Layers;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Acts.Placing;

/// <summary>
/// Picks the version of an act that plays: the first, in the file's order, whose conditions and needs hold and where everybody can get
/// to their mark, stand there and see the spot. Says of each it passes over what it lacks.
/// </summary>
internal sealed class ActChooser
{
    // The room a body takes on its mark, from over a step to its shoulders.
    private const float HalfWidth = 0.18f;
    private const float Low = 0.4f;
    private const float High = 1.5f;

    private const float EyeLine = 1;

    // How far from the mark the ground somebody can walk on may be.
    private const float Slack = 0.2f;

    // Marks of two acts are no nearer than this.
    private const float Apart = 0.5f;

    private readonly Game _game;
    private readonly ActPlacer _placer;
    private readonly Entity[] _found = new Entity[16];
    private readonly RayHit[] _hits = new RayHit[16];

    public ActChooser(Game game, ActPlacer placer)
    {
        _game = game;
        _placer = placer;
    }

    /// <summary>The version that plays and its layout; -1 for none. <paramref name="why"/> holds for each one before it what it lacks.</summary>
    public int Choose(ActFile file, ReadOnlySpan<Entity> cast, ReadOnlySpan<Vector3> taken, Span<ActRefusal> why, ActLayout layout)
    {
        for (int version = 0; version < file.Versions.Length; version++)
        {
            ActRefusal refusal = Try(file, version, cast, taken, true, 0, layout);
            if (refusal.Type != ActRefusalType.None && file.Spot.TurnToPicture > 0)
            {
                refusal = Try(file, version, cast, taken, false, 0, layout);
            }

            // What it says is lacking is what is as the thing stands.
            for (int quarters = 1; quarters < 4 && file.Spot.Turns && refusal.Type != ActRefusalType.None; quarters++)
            {
                ActRefusal other = Try(file, version, cast, taken, false, quarters, layout);
                if (other.Type == ActRefusalType.None)
                {
                    refusal = other;
                }
            }

            if (refusal.Type == ActRefusalType.None)
            {
                return version;
            }

            refusal.Version = version;
            why[version] = refusal;
        }

        return -1;
    }

    /// <summary>What the version lacks with the cast as they stand; none for one that could play.</summary>
    public ActRefusal Ask(ActFile file, int version, ReadOnlySpan<Entity> cast, ActLayout layout)
    {
        ActRefusal refusal = Try(file, version, cast, ReadOnlySpan<Vector3>.Empty, true, 0, layout);
        refusal.Version = version;
        return refusal;
    }

    private ActRefusal Try(ActFile file, int index, ReadOnlySpan<Entity> cast, ReadOnlySpan<Vector3> taken, bool turned, int quarters, ActLayout layout)
    {
        ActVersion version = file.Versions[index];
        for (int role = 0; role < file.Roles.Length; role++)
        {
            ConditionSet when = version.When[role];
            if (cast[role].IsNone)
            {
                if (when.Conditions.Length > 0)
                {
                    return ActRefusal.Of(ActRefusalType.Missing, role, Entity.None);
                }

                continue;
            }

            RuleContext context = new RuleContext(cast[role], cast[0], _game.Facts, _game.EntityTags, _game.Entities);
            if (!when.Evaluate(in context))
            {
                return ActRefusal.Of(ActRefusalType.Condition, role, cast[role]);
            }
        }

        _placer.Place(file, version, cast, turned, quarters, layout);
        SetOnGround(file, layout);
        for (int i = 0; i < version.Needs.Length; i++)
        {
            ActNeed need = version.Needs[i];
            ActRefusalType lacks = Ask(in need, cast, layout);
            if (lacks != ActRefusalType.None)
            {
                return ActRefusal.Of(lacks, need.Role, cast[need.Role]);
            }
        }

        for (int role = 0; role < file.People; role++)
        {
            if (cast[role].IsNone || version.Marks[role].Stays)
            {
                continue;
            }

            ActRefusalType lacks = AskRoom(layout.Spot, layout.GetMark(role), version.Level, cast, taken);
            if (lacks != ActRefusalType.None)
            {
                return ActRefusal.Of(lacks, role, cast[role]);
            }
        }

        return default;
    }

    // A place of a thing may be over the ground, as a table's is, and the middle of two people in the air of a slope.
    private void SetOnGround(ActFile file, ActLayout layout)
    {
        Vector3 ground;
        PathFinder paths = _game.Navigation.Paths;
        if (paths.IsReady && paths.FindNearest(layout.Spot, EyeLine, out ground))
        {
            layout.Spot.Y = ground.Y;
        }
    }

    private ActRefusalType Ask(in ActNeed need, ReadOnlySpan<Entity> cast, ActLayout layout)
    {
        Entity who = cast[need.Role];
        Entity other = cast[need.Other];
        if (need.Type != ActNeedType.Beside && (who.IsNone || other.IsNone))
        {
            return ActRefusalType.Missing;
        }

        switch (need.Type)
        {
            case ActNeedType.Distance:
                return Vector3.Distance(_placer.GetGround(who), _placer.GetGround(other)) <= need.To ? ActRefusalType.None : ActRefusalType.TooFar;
            case ActNeedType.Side:
                return IsOnSide(who, other, need.From, need.To) ? ActRefusalType.None : ActRefusalType.WrongSide;
            case ActNeedType.Heights:
                return IsTaller(who, other, need.From, need.To) ? ActRefusalType.None : ActRefusalType.WrongHeight;
            case ActNeedType.Backed:
                return IsBacked(layout, need.Role, need.To, cast) ? ActRefusalType.None : ActRefusalType.NothingBehind;
            default:
                return IsBeside(layout.Spot, need.Tag, need.To) ? ActRefusalType.None : ActRefusalType.NothingBeside;
        }
    }

    private bool IsOnSide(Entity who, Entity other, float side, float within)
    {
        Vector3 way = _placer.GetGround(who) - _placer.GetGround(other);
        float yaw = MathF.Atan2(way.X, way.Z) - _placer.GetYaw(other);

        // Who looks along Z has their right at the angles below zero.
        float off = MathF.IEEERemainder(-yaw - float.DegreesToRadians(side), MathF.Tau);
        return MathF.Abs(off) <= float.DegreesToRadians(within);
    }

    private bool IsTaller(Entity who, Entity other, float from, float to)
    {
        float first;
        float second;
        if (!_placer.TryMeasureHeight(who, out first) || !_placer.TryMeasureHeight(other, out second))
        {
            return false;
        }

        float taller = first - second;
        return taller >= from && taller <= to;
    }

    private bool IsBacked(ActLayout layout, int role, float within, ReadOnlySpan<Entity> cast)
    {
        Vector3 from = layout.GetMark(role) + new Vector3(0, EyeLine, 0);
        float yaw = layout.GetFacing(role);
        Vector3 back = new Vector3(-MathF.Sin(yaw), 0, -MathF.Cos(yaw));
        return IsBlocked(from, back, within, LayerMask.Of(PhysicsLayerType.Static), cast);
    }

    private bool IsBeside(Vector3 spot, Tag tag, float within)
    {
        TagTable tags = _game.EntityTags;
        tags.Watch(tag);
        ReadOnlySpan<Entity> carriers = tags.GetCarriers(tag);
        for (int i = 0; i < carriers.Length; i++)
        {
            if (_game.Transforms.Has(carriers[i]) && Vector3.Distance(_game.Transforms.GetWorldPosition(carriers[i]), spot) <= within)
            {
                return true;
            }
        }

        return false;
    }

    private ActRefusalType AskRoom(Vector3 spot, Vector3 mark, float level, ReadOnlySpan<Entity> cast, ReadOnlySpan<Vector3> taken)
    {
        PathFinder paths = _game.Navigation.Paths;
        if (paths.TileCount == 0)
        {
            // No ways are worked out where nobody plays, as in the editor: there the ground is what is under the mark.
            Ray down = new Ray(mark + new Vector3(0, EyeLine, 0), -Vector3.UnitY);
            RayHit hit;
            if (!_game.Physics.Raycast(in down, 2 * EyeLine, LayerMask.Of(PhysicsLayerType.Static), out hit))
            {
                return ActRefusalType.NoGround;
            }

            if (MathF.Abs(hit.Point.Y - spot.Y) > level)
            {
                return ActRefusalType.Uneven;
            }
        }
        else if (paths.IsReady)
        {
            Vector3 ground;
            if (!paths.FindNearest(mark, Slack + EyeLine, out ground) || Vector2.Distance(new Vector2(ground.X, ground.Z), new Vector2(mark.X, mark.Z)) > Slack)
            {
                return ActRefusalType.NoGround;
            }

            if (MathF.Abs(ground.Y - spot.Y) > level)
            {
                return ActRefusalType.Uneven;
            }

            mark.Y = ground.Y;
        }

        for (int i = 0; i < taken.Length; i++)
        {
            if (Vector3.Distance(taken[i], mark) < Apart)
            {
                return ActRefusalType.Taken;
            }
        }

        Bounds room = new Bounds(mark + new Vector3(-HalfWidth, Low, -HalfWidth), mark + new Vector3(HalfWidth, High, HalfWidth));
        int count = _game.Physics.Overlap(in room, LayerMask.Solids, _found);
        for (int i = 0; i < count; i++)
        {
            if (!cast.Contains(_found[i]) && _game.Physics.HasBody(_found[i]))
            {
                return ActRefusalType.NoRoom;
            }
        }

        Vector3 way = mark - spot;
        way.Y = 0;
        float distance = way.Length();
        if (distance > HalfWidth && IsBlocked(spot + new Vector3(0, EyeLine, 0), way / distance, distance, LayerMask.Of(PhysicsLayerType.Static), cast))
        {
            return ActRefusalType.InTheWay;
        }

        return ActRefusalType.None;
    }

    private bool IsBlocked(Vector3 from, Vector3 way, float distance, LayerMask layers, ReadOnlySpan<Entity> cast)
    {
        Ray ray = new Ray(from, way);
        int count = _game.Physics.RaycastAll(in ray, distance, layers, _hits);
        for (int i = 0; i < count; i++)
        {
            if (!cast.Contains(_hits[i].Entity) && _game.Physics.HasBody(_hits[i].Entity))
            {
                return true;
            }
        }

        return false;
    }
}
