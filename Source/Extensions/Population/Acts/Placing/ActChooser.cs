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

    /// <summary>What the version lacks about the spot of the layout, with the cast as they stand; none for one that could play.</summary>
    public ActRefusal Ask(ActFile file, int version, ReadOnlySpan<Entity> cast, ActLayout layout)
    {
        ActRefusal refusal = AskWhen(file, file.Versions[version], cast);
        if (refusal.Type == ActRefusalType.None)
        {
            _placer.Lay(file, file.Versions[version], cast, layout);
            refusal = AskPlaces(file, file.Versions[version], cast, ReadOnlySpan<Vector3>.Empty, layout);
        }

        refusal.Version = version;
        return refusal;
    }

    private ActRefusal Try(ActFile file, int index, ReadOnlySpan<Entity> cast, ReadOnlySpan<Vector3> taken, bool turned, int quarters, ActLayout layout)
    {
        ActVersion version = file.Versions[index];
        ActRefusal refusal = AskWhen(file, version, cast);
        if (refusal.Type != ActRefusalType.None)
        {
            return refusal;
        }

        _placer.Place(file, version, cast, turned, quarters, layout);
        SetOnGround(file, layout);
        return AskPlaces(file, version, cast, taken, layout);
    }

    // What each role has to be or do.
    private ActRefusal AskWhen(ActFile file, ActVersion version, ReadOnlySpan<Entity> cast)
    {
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

            // Asked of the role as its rules' target, with the one who leads as their instigator.
            RuleContext context = new RuleContext(cast[0], cast[role], _game.Facts, _game.EntityTags, _game.Entities);
            if (!when.Evaluate(in context))
            {
                ActRefusal refusal = ActRefusal.Of(ActRefusalType.Condition, role, cast[role]);
                refusal.Failed = when.FindFailed(in context);
                return refusal;
            }
        }

        return default;
    }

    // What the version asks of where they stand and of the marks.
    private ActRefusal AskPlaces(ActFile file, ActVersion version, ReadOnlySpan<Entity> cast, ReadOnlySpan<Vector3> taken, ActLayout layout)
    {
        for (int i = 0; i < version.Needs.Length; i++)
        {
            ActNeed need = version.Needs[i];
            ActRefusal refusal = Ask(in need, cast, layout);
            if (refusal.Type != ActRefusalType.None)
            {
                return refusal;
            }
        }

        for (int role = 0; role < file.People; role++)
        {
            if (cast[role].IsNone || version.Marks[role].Stays)
            {
                continue;
            }

            float uneven;
            ActRefusalType lacks = AskRoom(layout.Spot, layout.GetMark(role), version.Level, cast, taken, out uneven);
            if (lacks != ActRefusalType.None)
            {
                ActRefusal refusal = ActRefusal.Of(lacks, role, cast[role]);
                refusal.Is = uneven;
                refusal.To = version.Level;
                return refusal;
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

    private ActRefusal Ask(in ActNeed need, ReadOnlySpan<Entity> cast, ActLayout layout)
    {
        Entity who = cast[need.Role];
        Entity other = cast[need.Other];
        ActRefusal refusal = ActRefusal.Of(ActRefusalType.None, need.Role, who);
        refusal.From = need.From;
        refusal.To = need.To;
        if (need.Type != ActNeedType.Beside && (who.IsNone || other.IsNone))
        {
            refusal.Type = ActRefusalType.Missing;
            return refusal;
        }

        bool isMet;
        ActRefusalType lacks;
        switch (need.Type)
        {
            case ActNeedType.Distance:
                refusal.Is = Vector3.Distance(_placer.GetGround(who), _placer.GetGround(other));
                isMet = refusal.Is <= need.To;
                lacks = ActRefusalType.TooFar;
                break;
            case ActNeedType.Side:
                isMet = IsOnSide(who, other, need.From, need.To);
                lacks = ActRefusalType.WrongSide;
                break;
            case ActNeedType.Heights:
                isMet = TryCompare(who, other, out refusal.Is) && refusal.Is >= need.From && refusal.Is <= need.To;
                lacks = ActRefusalType.WrongHeight;
                break;
            case ActNeedType.Backed:
                isMet = IsBacked(layout, need.Role, need.To, cast);
                lacks = ActRefusalType.NothingBehind;
                break;
            default:
                isMet = IsBeside(layout.Spot, need.Tag, need.To);
                lacks = ActRefusalType.NothingBeside;
                break;
        }

        if (!isMet)
        {
            refusal.Type = lacks;
        }

        return refusal;
    }

    private bool IsOnSide(Entity who, Entity other, float side, float within)
    {
        Vector3 way = _placer.GetGround(who) - _placer.GetGround(other);
        float yaw = MathF.Atan2(way.X, way.Z) - _placer.GetYaw(other);

        // Who looks along Z has their right at the angles below zero.
        float off = MathF.IEEERemainder(-yaw - float.DegreesToRadians(side), MathF.Tau);
        return MathF.Abs(off) <= float.DegreesToRadians(within);
    }

    // By how much the one is taller than the other.
    private bool TryCompare(Entity who, Entity other, out float taller)
    {
        float first;
        float second;
        bool isKnown = _placer.TryMeasureHeight(who, out first);
        isKnown &= _placer.TryMeasureHeight(other, out second);
        taller = first - second;
        return isKnown;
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

    private ActRefusalType AskRoom(Vector3 spot, Vector3 mark, float level, ReadOnlySpan<Entity> cast, ReadOnlySpan<Vector3> taken, out float uneven)
    {
        uneven = 0;
        PathFinder paths = _game.Navigation.Paths;
        if (paths.TileCount == 0)
        {
            // No ways are worked out where nobody plays, as in the editor: there the ground is what is under the mark.
            Vector3 ground;
            if (!_placer.TryFindGround(mark, out ground))
            {
                return ActRefusalType.NoGround;
            }

            uneven = MathF.Abs(ground.Y - spot.Y);
            if (uneven > level)
            {
                return ActRefusalType.Uneven;
            }

            mark.Y = ground.Y;
        }
        else if (paths.IsReady)
        {
            Vector3 ground;
            if (!paths.FindNearest(mark, Slack + EyeLine, out ground) || Vector2.Distance(new Vector2(ground.X, ground.Z), new Vector2(mark.X, mark.Z)) > Slack)
            {
                return ActRefusalType.NoGround;
            }

            uneven = MathF.Abs(ground.Y - spot.Y);
            if (uneven > level)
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
