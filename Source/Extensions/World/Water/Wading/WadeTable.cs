using System;
using System.Numerics;
using Straylight.Extensions.Water.Bodies;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Navigation.Movers;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Water.Wading;

/// <summary>
/// Movers that know water: after they moved, each is slowed by how deep it stands and one that swims is lifted off the bed to the
/// surface; it walks the bed's ways all the same. How it stands is told by its tags <c>Water.Wading</c>, <c>Water.Swimming</c> and
/// <c>Water.Under</c>. No current carries a mover: where it goes is the player's.
/// </summary>
public sealed class WadeTable
{
    // The states change at depths a little apart, so waves at a bank don't turn them on and off.
    private const float WetDepth = 0.08f;
    private const float DryDepth = 0.03f;
    private const float Slack = 0.12f;

    // A head is so many times higher than where one begins to float.
    private const float HeadDepth = 1.3f;

    private const float LeastSpeedScale = 0.45f;
    private const float StepWay = 0.7f;
    private const float SplashSpeed = 1;
    private const float LegRadius = 0.16f;
    private const float BodyRadius = 0.32f;

    // Standing on ground this far under a bed is standing under the water's bed, not in the water.
    private const float BedMargin = 0.75f;

    private readonly Game _game;
    private readonly WaterTable _waters;
    private readonly RippleList _ripples;
    private readonly WaterSounds _sounds;
    private readonly uint _deepKind;
    private readonly Tag[] _tags = new Tag[4];
    private readonly ComponentTable<WadeRow> _rows = new ComponentTable<WadeRow>();

    internal WadeTable(Game game, WaterTable waters, RippleList ripples, WaterSounds sounds)
    {
        _game = game;
        _waters = waters;
        _ripples = ripples;
        _sounds = sounds;
        _deepKind = 1u << waters.Ground.Deep;
        _tags[(int)WadeStateType.Wading] = game.Tags.Declare("Water.Wading");
        _tags[(int)WadeStateType.Swimming] = game.Tags.Declare("Water.Swimming");
        _tags[(int)WadeStateType.Under] = game.Tags.Declare("Water.Under");
    }

    public int Count
    {
        get
        {
            return _rows.Count;
        }
    }

    /// <summary>
    /// Lets a mover wade, and swim from the depth it floats in; one that does not swim finds no way through deep water.
    /// </summary>
    public void Add(Entity entity, float floatDepth, bool swims)
    {
        if (!_rows.Has(entity))
        {
            _rows.Add(entity);
        }

        ref WadeRow row = ref _rows.Get(entity);
        row.FloatDepth = floatDepth;
        row.Swims = swims;
        row.IsMet = false;
    }

    public bool Has(Entity entity)
    {
        return _rows.Has(entity);
    }

    public float GetFloatDepth(Entity entity)
    {
        return _rows.Get(entity).FloatDepth;
    }

    public bool Swims(Entity entity)
    {
        return _rows.Get(entity).Swims;
    }

    public void Remove(Entity entity)
    {
        int row;
        if (!_rows.TryGetRow(entity, out row))
        {
            return;
        }

        ChangeState(entity, ref _rows.Rows[row], WadeStateType.Dry);
        MoverTable movers = _game.Navigation.Movers;
        if (movers.Has(entity))
        {
            movers.SetMedium(entity, 1, 0);
            uint refused = movers.GetDescription(entity).RefusedKinds;
            movers.SetRefusedKinds(entity, refused & ~_deepKind);
        }

        _rows.Remove(entity);
    }

    public WadeStateType GetState(Entity entity)
    {
        return _rows.Get(entity).State;
    }

    /// <summary>How deep the water is over the ground it stands on or swims over, 0 on dry land.</summary>
    public float GetDepth(Entity entity)
    {
        return _rows.Get(entity).Depth;
    }

    internal void Update(float seconds)
    {
        MoverTable movers = _game.Navigation.Movers;
        ReadOnlySpan<Entity> entities = _rows.Entities;
        Span<WadeRow> rows = _rows.Rows;
        for (int i = 0; i < rows.Length; i++)
        {
            Entity entity = entities[i];
            if (movers.Has(entity))
            {
                Wade(entity, ref rows[i], movers, seconds);
            }
        }
    }

    internal void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = 0; i < destroyed.Length && _rows.Count > 0; i++)
        {
            _rows.Remove(destroyed[i]);
        }
    }

    private static WadeStateType FindState(in WadeRow row, float depth)
    {
        float wet = row.State == WadeStateType.Dry ? WetDepth : DryDepth;
        if (depth < wet)
        {
            return WadeStateType.Dry;
        }

        float deep = row.Swims ? row.FloatDepth : row.FloatDepth * HeadDepth;
        if (row.State >= WadeStateType.Swimming)
        {
            deep -= Slack;
        }

        if (depth < deep)
        {
            return WadeStateType.Wading;
        }

        return row.Swims ? WadeStateType.Swimming : WadeStateType.Under;
    }

    private void Wade(Entity entity, ref WadeRow row, MoverTable movers, float seconds)
    {
        Vector3 ground = movers.GetGround(entity);
        WaterSample sample;
        float depth = 0;
        bool isIn = _waters.TrySample(ground, out sample) && sample.Height > ground.Y && sample.Height - sample.Depth < ground.Y + BedMargin;
        if (isIn)
        {
            depth = sample.Height - ground.Y;
        }

        if (!row.IsMet)
        {
            // One put down in the water, as a loaded game does a swimmer, is met where it is.
            Meet(entity, ref row, movers);
        }

        WadeStateType before = row.State;
        row.Depth = depth;
        WadeStateType state = FindState(in row, depth);
        ChangeState(entity, ref row, state);
        float slowed = float.Lerp(1, LeastSpeedScale, Math.Clamp(depth / row.FloatDepth, 0, 1));
        float lift = row.Swims ? MathF.Max(depth - row.FloatDepth, 0) : 0;
        movers.SetMedium(entity, slowed, lift);
        if (row.State != WadeStateType.Dry)
        {
            Vector3 surface = new Vector3(ground.X, sample.Height, ground.Z);
            Vector3 velocity = movers.GetVelocity(entity);
            Stir(ref row, before, surface, velocity, sample.Body, seconds);
        }
    }

    private void Meet(Entity entity, ref WadeRow row, MoverTable movers)
    {
        row.IsMet = true;
        uint refused = movers.GetDescription(entity).RefusedKinds & ~_deepKind;
        movers.SetRefusedKinds(entity, row.Swims ? refused : refused | _deepKind);
        if (!row.Swims || movers.GetLift(entity) > 0)
        {
            return;
        }

        // Its feet are not on the bed but at its own depth under the surface: it was saved swimming.
        Vector3 feet = movers.GetGround(entity);
        float level;
        float whole;
        if (_waters.TryGetLevel(feet.X, feet.Z, out level, out whole) && whole > row.FloatDepth + Slack && MathF.Abs(level - row.FloatDepth - feet.Y) < Slack * 2)
        {
            movers.PutLifted(entity, whole - row.FloatDepth);
        }
    }

    // Rings from its legs, a splash as it runs in, a step heard every so many metres.
    private void Stir(ref WadeRow row, WadeStateType before, Vector3 surface, Vector3 velocity, Entity body, float seconds)
    {
        float speed = velocity.Length();
        if (speed < 0.05f)
        {
            return;
        }

        float radius = row.State == WadeStateType.Wading ? LegRadius : BodyRadius;
        _ripples.Touch(surface, radius, velocity);
        if (before == WadeStateType.Dry && speed > SplashSpeed)
        {
            _ripples.Add(surface, BodyRadius, -0.02f * speed);
            _sounds.Splash(body, surface);
        }

        row.Way += speed * seconds;
        if (row.Way >= StepWay)
        {
            row.Way = 0;
            _sounds.Wade(body, surface);
        }
    }

    private void ChangeState(Entity entity, ref WadeRow row, WadeStateType state)
    {
        if (state == row.State)
        {
            return;
        }

        if (row.State != WadeStateType.Dry)
        {
            _game.EntityTags.Revoke(entity, _tags[(int)row.State]);
        }

        if (state != WadeStateType.Dry)
        {
            _game.EntityTags.Grant(entity, _tags[(int)state]);
        }

        row.State = state;
    }
}
