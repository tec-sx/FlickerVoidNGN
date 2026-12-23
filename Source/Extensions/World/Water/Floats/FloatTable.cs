using System;
using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics;
using Straylight.Framework.Physics.Bodies;
using Straylight.Framework.Physics.Shapes;

namespace Straylight.Extensions.Water.Floats;

/// <summary>
/// Bodies that float: before the physics steps, each that is awake is given the plane and the flow of the water it lies in
/// (<see cref="Straylight.Framework.Physics.Fluids.FluidTable"/>). One asleep is neither read nor woken, unless the water moved under it.
/// </summary>
public sealed class FloatTable
{
    // A surface that moved this far under a sleeper wakes it.
    private const float WakingMove = 0.05f;

    // From this speed through the water a float leaves a wake, and falling in at this one it splashes.
    private const float WakeSpeed = 0.3f;
    private const float SplashSpeed = 2;

    // A float parts the water at five places at once, each with so much of its speed, a little inside of its corners, where a hull is.
    private const float WakeShare = 0.6f;
    private const float WakeInset = 0.75f;
    private const float LeastFall = 0.02f;
    private const float StrengthOfSpeed = 0.03f;

    private readonly Game _game;
    private readonly WaterTable _waters;
    private readonly RippleList _ripples;
    private readonly WaterSounds _sounds;
    private readonly ComponentTable<FloatRow> _rows = new ComponentTable<FloatRow>();

    internal FloatTable(Game game, WaterTable waters, RippleList ripples, WaterSounds sounds)
    {
        _game = game;
        _waters = waters;
        _ripples = ripples;
        _sounds = sounds;
    }

    public int Count
    {
        get
        {
            return _rows.Count;
        }
    }

    /// <summary>Lets a body float, or changes how it does; the row is the scene's.</summary>
    public void Add(Entity entity, in FloatDescription description)
    {
        Put(entity, in description, false);
    }

    /// <summary>The same for a system that floats a body of its own, as a boat its hull: no scene file keeps the row.</summary>
    public void AddOwned(Entity entity, in FloatDescription description)
    {
        Put(entity, in description, true);
    }

    public bool Has(Entity entity)
    {
        return _rows.Has(entity);
    }

    public bool IsOwned(Entity entity)
    {
        return _rows.Get(entity).IsOwned;
    }

    public FloatDescription GetDescription(Entity entity)
    {
        return _rows.Get(entity).Description;
    }

    public void Remove(Entity entity)
    {
        if (_rows.Remove(entity) && _game.Physics.HasBody(entity))
        {
            _game.Physics.Fluids.Remove(entity);
        }
    }

    public bool IsAfloat(Entity entity)
    {
        return _rows.Get(entity).Submerged > 0;
    }

    /// <summary>How much of it was under the water when it was last awake, 0 to 1.</summary>
    public float GetSubmerged(Entity entity)
    {
        return _rows.Get(entity).Submerged;
    }

    internal void Update(float seconds)
    {
        PhysicsManager physics = _game.Physics;
        ReadOnlySpan<Entity> entities = _rows.Entities;
        Span<FloatRow> rows = _rows.Rows;
        for (int i = 0; i < rows.Length; i++)
        {
            Entity entity = entities[i];
            if (!physics.HasBody(entity) || physics.GetKind(entity) != BodyKindType.Dynamic)
            {
                continue;
            }

            if (physics.IsAwake(entity) || WaterMovedUnder(entity, in rows[i]))
            {
                Hold(entity, ref rows[i], seconds);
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

    private void Put(Entity entity, in FloatDescription description, bool isOwned)
    {
        if (!_rows.Has(entity))
        {
            _rows.Add(entity);
        }

        ref FloatRow row = ref _rows.Get(entity);
        row.Description = description;
        row.IsOwned = isOwned;
    }

    private Waterline MakeWaterline(Entity entity, in FloatDescription description)
    {
        Vector3 position;
        Quaternion rotation;
        _game.Physics.GetDrawnPlace(entity, out position, out rotation);
        Vector3 middle;
        Vector3 half;
        ShapeBox(entity, in description, out middle, out half);
        Vector3 centre = position + Vector3.Transform(middle, rotation);
        return new Waterline(centre, rotation, half);
    }

    private void ShapeBox(Entity entity, in FloatDescription description, out Vector3 middle, out Vector3 half)
    {
        ShapeHandle shape = _game.Physics.GetShape(entity);
        Bounds box = _game.Physics.Shapes.GetBounds(shape);
        middle = (box.Min + box.Max) / 2;
        half = description.Extent;
        if (half == Vector3.Zero)
        {
            half = (box.Max - box.Min) / 2;
        }

        half = Vector3.Max(half, new Vector3(0.01f));
    }

    private bool WaterMovedUnder(Entity entity, in FloatRow row)
    {
        ReadOnlySpan<Bounds> changes = _waters.Changes;
        if (changes.Length == 0)
        {
            return false;
        }

        Waterline line = MakeWaterline(entity, in row.Description);
        bool isNear = false;
        for (int i = 0; i < changes.Length && !isNear; i++)
        {
            Bounds box = changes[i];
            isNear = line.Centre.X >= box.Min.X && line.Centre.X <= box.Max.X && line.Centre.Z >= box.Min.Z && line.Centre.Z <= box.Max.Z;
        }

        float level;
        bool moved = isNear && _waters.TryGetLevel(line.Centre.X, line.Centre.Z, out level, out _) && MathF.Abs(level - row.Surface) > WakingMove;
        if (moved)
        {
            _game.Physics.Wake(entity);
        }

        return moved;
    }

    private void Hold(Entity entity, ref FloatRow row, float seconds)
    {
        PhysicsManager physics = _game.Physics;
        FloatDescription description = row.Description;
        Waterline line = MakeWaterline(entity, in description);
        Span<Vector3> points = stackalloc Vector3[Waterline.Points];
        Span<WaterSample> samples = stackalloc WaterSample[Waterline.Points];
        line.WritePoints(points);
        _waters.Sample(points, line.Least, samples);
        bool wasAfloat = row.Submerged > 0;
        if (!line.Fit(samples) || line.Submerged <= 0)
        {
            row.Submerged = 0;
            if (wasAfloat)
            {
                physics.Fluids.Remove(entity);
            }

            return;
        }

        float rising = wasAfloat && seconds > 0 ? (line.Surface.Y - row.Surface) / seconds : 0;
        row.Surface = line.Surface.Y;
        row.Submerged = line.Submerged;
        physics.Fluids.Set(entity, line.Surface, line.Normal, line.Flow, description.Buoyancy, description.LinearDrag, description.AngularDrag);
        Vector3 velocity = physics.GetVelocity(entity);
        if (!wasAfloat && velocity.Y < -SplashSpeed)
        {
            _ripples.Add(line.Surface, line.Least / 2, velocity.Y * StrengthOfSpeed);
            _sounds.Splash(line.Body, line.Surface);
        }

        if (description.Wake > 0 && line.Submerged < 1)
        {
            Vector3 water = new Vector3(line.Flow.X, rising, line.Flow.Z);
            LeaveWake(entity, in line, points, water, description.Wake * WakeShare);
        }
    }

    // Its sides press on the water as they move through it, so a rocking crate rings and a hull draws its wake.
    private void LeaveWake(Entity entity, in Waterline line, ReadOnlySpan<Vector3> points, Vector3 water, float wake)
    {
        float radius = line.Least / 4;
        for (int i = 0; i < points.Length; i++)
        {
            Vector3 point = Vector3.Lerp(line.Centre, points[i], WakeInset);
            point.Y = line.Surface.Y;
            Vector3 through = _game.Physics.GetPointVelocity(entity, point) - water;
            Vector3 level = new Vector3(through.X, 0, through.Z);
            if (level.Length() < WakeSpeed)
            {
                through = new Vector3(0, through.Y, 0);
            }

            if (MathF.Abs(through.Y) > LeastFall || through.X != 0 || through.Z != 0)
            {
                _ripples.Touch(point, radius, through * wake);
            }
        }
    }
}
