using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics;
using Straylight.Framework.Physics.Layers;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Navigation.Perception;

/// <summary>
/// Who sees and hears whom. A perceiver looks at its own interval, the perceivers spread over it: it asks the near-by grid for the
/// perceivables within its sight, keeps those within its view whose middle its eyes reach past walls, and compares them with what it
/// saw before, so having seen and having lost are rows in lists. A perceivable taken away is lost by everyone seeing it. A noise
/// is heard at once by every perceiver within its hearing of it, found through a grid of their own. Pattern: Data-oriented table.
/// </summary>
public sealed class PerceptionTable
{
    /// <summary>The farthest a perceiver sees or hears, in metres.</summary>
    public const float MostRange = 200;

    private const float LineTolerance = 0.05f;

    private static readonly LayerMask Walls = LayerMask.Of(PhysicsLayerType.Static).With(PhysicsLayerType.Moving).With(PhysicsLayerType.Loose);

    private readonly TransformManager _transforms;
    private readonly PhysicsManager _physics;
    private readonly ProximityGrid _proximity;
    private readonly ProximityGrid _ears;
    private readonly EntityMap _perceivers = new EntityMap(64);
    private PerceiverDescription[] _descriptions = new PerceiverDescription[64];
    private double[] _nextLooks = new double[64];
    private Entity[][] _seen = new Entity[64][];
    private int[] _seenCounts = new int[64];
    private readonly EntityMap _perceivables = new EntityMap(64);
    private float[] _heights = new float[64];
    private Tag[] _kinds = new Tag[64];
    private Noise[] _noises = new Noise[16];
    private int _noiseCount;
    private PerceptionEvent[] _seenEvents = new PerceptionEvent[16];
    private int _seenEventCount;
    private PerceptionEvent[] _lostEvents = new PerceptionEvent[16];
    private int _lostEventCount;
    private PerceptionEvent[] _heardEvents = new PerceptionEvent[16];
    private int _heardEventCount;
    private PerceptionEvent[] _gone = new PerceptionEvent[16];
    private int _goneCount;
    private Entity[] _looked = new Entity[64];
    private readonly RayHit[] _hits = new RayHit[8];
    private double _time;
    private float _farthestHearing;
    private int _looks;
    private int _rays;

    // The row whose look comes first: where the last update ran out of rays, else 0.
    private int _firstRow;

    internal PerceptionTable(TransformManager transforms, PhysicsManager physics, TagRegistry tags, ProximityGrid proximity, float cellSize)
    {
        _transforms = transforms;
        _physics = physics;
        _proximity = proximity;
        _ears = new ProximityGrid(transforms, tags, cellSize);
    }

    public int PerceiverCount
    {
        get
        {
            return _perceivers.Count;
        }
    }

    public int PerceivableCount
    {
        get
        {
            return _perceivables.Count;
        }
    }

    /// <summary>The looks taken in the last update.</summary>
    public int Looks
    {
        get
        {
            return _looks;
        }
    }

    /// <summary>The rays the last update's looks cast.</summary>
    public int Rays
    {
        get
        {
            return _rays;
        }
    }

    /// <summary>
    /// As many rays as an update's looks cast before the rest wait for the next one, where they come first. A look is never cut
    /// short, so the last may go over it.
    /// </summary>
    public int RaysPerFrame { get; set; } = 1000;

    /// <summary>What came into a perceiver's sight in the last update.</summary>
    public ReadOnlySpan<PerceptionEvent> Seen
    {
        get
        {
            return new ReadOnlySpan<PerceptionEvent>(_seenEvents, 0, _seenEventCount);
        }
    }

    /// <summary>What went out of a perceiver's sight in the last update, or was taken away while seen.</summary>
    public ReadOnlySpan<PerceptionEvent> Lost
    {
        get
        {
            return new ReadOnlySpan<PerceptionEvent>(_lostEvents, 0, _lostEventCount);
        }
    }

    /// <summary>The noises heard in the last update, by each perceiver that heard one.</summary>
    public ReadOnlySpan<PerceptionEvent> Heard
    {
        get
        {
            return new ReadOnlySpan<PerceptionEvent>(_heardEvents, 0, _heardEventCount);
        }
    }

    public void AddPerceiver(Entity entity, in PerceiverDescription description)
    {
        if (!(description.Interval > 0) || !Finite.Is(description.Interval) || !Finite.Is(description.SightAngle) || !Finite.Is(description.EyeHeight))
        {
            throw new ArgumentException("A perceiver looks at an interval of more than no time, its angle and its eyes' height being numbers.", nameof(description));
        }

        if (!(description.SightRange >= 0 && description.SightRange <= MostRange && description.HearingRange >= 0 && description.HearingRange <= MostRange))
        {
            throw new ArgumentException("A perceiver sees and hears 0 to 200 metres far.", nameof(description));
        }

        if (!(description.NearRange >= 0 && description.NearRange <= description.SightRange))
        {
            throw new ArgumentException("A perceiver sees all round it from 0 metres to as far as it sees.", nameof(description));
        }

        int row = _perceivers.Add(entity);
        if (row == _descriptions.Length)
        {
            GrowPerceivers();
        }

        _descriptions[row] = description;
        float spread = (row * 0.618034f) % 1;
        _nextLooks[row] = _time + description.Interval * spread;
        _seen[row] = Array.Empty<Entity>();
        _seenCounts[row] = 0;
        _ears.Track(entity, Tag.None);
        _farthestHearing = MathF.Max(_farthestHearing, description.HearingRange);
    }

    /// <summary>Something perceivers may see, its middle at the height given over its place, under the kind; it is tracked in the near-by grid under that kind.</summary>
    public void AddPerceivable(Entity entity, float height, Tag kind)
    {
        int row = _perceivables.GetRow(entity);
        if (row < 0)
        {
            row = _perceivables.Add(entity);
            if (row == _heights.Length)
            {
                Array.Resize(ref _heights, row * 2);
                Array.Resize(ref _kinds, row * 2);
            }
        }

        _heights[row] = height;
        _kinds[row] = kind;
        _proximity.Track(entity, kind);
    }

    public bool IsPerceiver(Entity entity)
    {
        return _perceivers.Has(entity);
    }

    public bool IsPerceivable(Entity entity)
    {
        return _perceivables.Has(entity);
    }

    public PerceiverDescription GetPerceiver(Entity entity)
    {
        return _descriptions[PerceiverRow(entity)];
    }

    public float GetHeight(Entity entity)
    {
        return _heights[PerceivableRow(entity)];
    }

    public Tag GetKind(Entity entity)
    {
        return _kinds[PerceivableRow(entity)];
    }

    /// <summary>Takes away both of the entity's parts, perceiver and perceivable; those seeing it lose it at the next update's lists.</summary>
    public void Remove(Entity entity)
    {
        RemovePerceivable(entity);
        RemovePerceiver(entity);
    }

    public void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = 0; i < destroyed.Length; i++)
        {
            Remove(destroyed[i]);
        }
    }

    public bool RemovePerceiver(Entity entity)
    {
        int row;
        int moved;
        if (!_perceivers.Remove(entity, out row, out moved))
        {
            return false;
        }

        float hearing = _descriptions[row].HearingRange;
        if (row != moved)
        {
            _descriptions[row] = _descriptions[moved];
            _nextLooks[row] = _nextLooks[moved];
            _seen[row] = _seen[moved];
            _seenCounts[row] = _seenCounts[moved];
        }

        _seen[moved] = Array.Empty<Entity>();
        _ears.Untrack(entity);
        if (hearing >= _farthestHearing)
        {
            _farthestHearing = 0;
            for (int i = 0; i < _perceivers.Count; i++)
            {
                _farthestHearing = MathF.Max(_farthestHearing, _descriptions[i].HearingRange);
            }
        }

        return true;
    }

    public bool RemovePerceivable(Entity entity)
    {
        int row;
        int moved;
        int perceivable = _perceivables.GetRow(entity);
        if (perceivable < 0)
        {
            return false;
        }

        Vector3 point = _proximity.GetPosition(entity) + new Vector3(0, _heights[perceivable], 0);
        Tag kind = _kinds[perceivable];
        _perceivables.Remove(entity, out row, out moved);
        if (row != moved)
        {
            _heights[row] = _heights[moved];
            _kinds[row] = _kinds[moved];
        }

        _proximity.Untrack(entity);
        LoseEverywhere(entity, point, kind);
        return true;
    }

    /// <summary>A noise at the point, heard at the next update by the perceivers within their hearing range times its loudness; the source hears its own noise not.</summary>
    public void MakeNoise(Vector3 point, float loudness, Entity source, Tag kind)
    {
        if (_noiseCount == _noises.Length)
        {
            Array.Resize(ref _noises, _noises.Length * 2);
        }

        ref Noise noise = ref _noises[_noiseCount];
        noise.Point = point;
        noise.Loudness = loudness;
        noise.Source = source;
        noise.Kind = kind;
        _noiseCount++;
    }

    /// <summary>Whether the target was in the perceiver's sight at its last look.</summary>
    public bool CanSee(Entity perceiver, Entity target)
    {
        int row = _perceivers.GetRow(perceiver);
        if (row < 0)
        {
            return false;
        }

        Entity[] seen = _seen[row];
        int count = _seenCounts[row];
        for (int i = 0; i < count; i++)
        {
            if (seen[i] == target)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Whether the perceiver has the point in its view now, wherever it looked last, and whether something solid stands before it;
    /// for asking about places nobody is at.
    /// </summary>
    public bool HasInView(Entity perceiver, Vector3 point, out bool isHidden)
    {
        isHidden = false;
        ref PerceiverDescription senses = ref _descriptions[PerceiverRow(perceiver)];
        Vector3 eyes = _transforms.GetWorldPosition(perceiver) + new Vector3(0, senses.EyeHeight, 0);
        Vector3 toward = point - eyes;
        float distance = toward.Length();
        if (distance > senses.SightRange)
        {
            return false;
        }

        if (senses.SightAngle < MathF.Tau - 1e-4f && distance > senses.NearRange)
        {
            Vector3 forward = Vector3.Transform(Vector3.UnitZ, _transforms.GetWorldRotation(perceiver));
            Vector2 facing = new Vector2(forward.X, forward.Z);
            float length = facing.Length();
            if (length >= 1e-5f && IsBeside(toward, facing / length, MathF.Cos(senses.SightAngle * 0.5f)))
            {
                return false;
            }
        }

        if (senses.NeedsLineOfSight && distance > 1e-4f)
        {
            int rays = _rays;
            isHidden = IsHidden(perceiver, Entity.None, eyes, toward / distance, distance);
            _rays = rays;
        }

        return true;
    }

    /// <summary>What the perceiver saw at its last look.</summary>
    public ReadOnlySpan<Entity> GetSeen(Entity perceiver)
    {
        int row = PerceiverRow(perceiver);
        return new ReadOnlySpan<Entity>(_seen[row], 0, _seenCounts[row]);
    }

    /// <summary>Lays back what a perceiver saw, as a load does, telling no one.</summary>
    internal void SetSeen(Entity perceiver, ReadOnlySpan<Entity> seen)
    {
        int row = PerceiverRow(perceiver);
        Entity[] kept = _seen[row];
        if (kept.Length < seen.Length)
        {
            kept = new Entity[Math.Max(4, seen.Length)];
            _seen[row] = kept;
        }

        seen.CopyTo(kept);
        _seenCounts[row] = seen.Length;
    }

    internal void Update(float seconds)
    {
        _seenEventCount = 0;
        _lostEventCount = 0;
        _heardEventCount = 0;
        _looks = 0;
        _rays = 0;
        _time += seconds;
        for (int i = 0; i < _goneCount; i++)
        {
            Append(ref _lostEvents, ref _lostEventCount, _gone[i]);
        }

        _goneCount = 0;
        _ears.Update();
        Hear();
        TakeLooks();
    }

    private void TakeLooks()
    {
        ReadOnlySpan<Entity> perceivers = _perceivers.Entities;
        int first = _firstRow;
        _firstRow = 0;
        for (int i = 0; i < perceivers.Length; i++)
        {
            int row = (first + i) % perceivers.Length;
            if (_nextLooks[row] > _time)
            {
                continue;
            }

            if (_rays >= RaysPerFrame)
            {
                _firstRow = row;
                return;
            }

            float interval = _descriptions[row].Interval;
            double next = _nextLooks[row] + interval;
            if (next <= _time)
            {
                next = _time + interval;
            }

            _nextLooks[row] = next;
            Look(row, perceivers[row]);
            _looks++;
        }
    }

    private void Hear()
    {
        int noises = _noiseCount;
        _noiseCount = 0;
        for (int n = 0; n < noises; n++)
        {
            Noise noise = _noises[n];
            float reach = _farthestHearing * noise.Loudness;
            ReadOnlySpan<Entity> found = _ears.FindAllNear(noise.Point, reach, Tag.None);
            for (int i = 0; i < found.Length; i++)
            {
                Entity perceiver = found[i];
                if (perceiver == noise.Source)
                {
                    continue;
                }

                int row = _perceivers.GetRow(perceiver);
                float hearing = _descriptions[row].HearingRange * noise.Loudness;
                Vector3 place = _ears.GetPosition(perceiver);
                if (Vector3.DistanceSquared(place, noise.Point) > hearing * hearing)
                {
                    continue;
                }

                Append(ref _heardEvents, ref _heardEventCount, new PerceptionEvent(perceiver, noise.Source, noise.Point, noise.Kind, noise.Loudness));
            }
        }
    }

    private void Look(int row, Entity perceiver)
    {
        ref PerceiverDescription senses = ref _descriptions[row];
        Vector3 place = _transforms.GetWorldPosition(perceiver);
        Vector3 eyes = place + new Vector3(0, senses.EyeHeight, 0);
        Vector3 forward = Vector3.Transform(Vector3.UnitZ, _transforms.GetWorldRotation(perceiver));
        Vector2 facing = new Vector2(forward.X, forward.Z);
        float facingLength = facing.Length();
        bool all = senses.SightAngle >= MathF.Tau - 1e-4f || facingLength < 1e-5f;
        if (!all)
        {
            facing /= facingLength;
        }

        float halfCos = MathF.Cos(senses.SightAngle * 0.5f);
        float range = senses.SightRange;
        float rangeSquared = range * range;
        float nearSquared = senses.NearRange * senses.NearRange;
        ReadOnlySpan<Entity> found = _proximity.FindAllNear(eyes, range, senses.Notices);
        if (_looked.Length < found.Length)
        {
            _looked = new Entity[found.Length * 2];
        }

        int looked = 0;
        for (int i = 0; i < found.Length; i++)
        {
            Entity target = found[i];
            int targetRow = _perceivables.GetRow(target);
            if (target == perceiver || targetRow < 0)
            {
                continue;
            }

            Vector3 point = _proximity.GetPosition(target) + new Vector3(0, _heights[targetRow], 0);
            Vector3 toward = point - eyes;
            float distanceSquared = toward.LengthSquared();
            if (distanceSquared > rangeSquared)
            {
                continue;
            }

            if (!all && distanceSquared > nearSquared && IsBeside(toward, facing, halfCos))
            {
                continue;
            }

            if (senses.NeedsLineOfSight && distanceSquared > 1e-8f)
            {
                float distance = MathF.Sqrt(distanceSquared);
                if (IsHidden(perceiver, target, eyes, toward / distance, distance))
                {
                    continue;
                }
            }

            _looked[looked] = target;
            looked++;
        }

        Compare(row, perceiver, looked);
    }

    // Outside the angle the perceiver sees in, about where it faces.
    private static bool IsBeside(Vector3 toward, Vector2 facing, float halfCos)
    {
        float acrossSquared = toward.X * toward.X + toward.Z * toward.Z;
        float dot = toward.X * facing.X + toward.Z * facing.Y;
        return acrossSquared > 1e-8f && dot < halfCos * MathF.Sqrt(acrossSquared);
    }

    // Whether a wall or a moving body other than the two stands between the eyes and the target.
    private bool IsHidden(Entity perceiver, Entity target, Vector3 eyes, Vector3 direction, float distance)
    {
        Ray ray = new Ray(eyes, direction);
        float reach = distance - LineTolerance;
        RayHit hit;
        _rays++;
        if (!_physics.Raycast(in ray, reach, Walls, out hit))
        {
            return false;
        }

        if (hit.Entity != perceiver && hit.Entity != target)
        {
            return true;
        }

        _rays++;
        int hits = _physics.RaycastAll(in ray, reach, Walls, _hits);
        for (int i = 0; i < hits; i++)
        {
            Entity entity = _hits[i].Entity;
            if (entity != perceiver && entity != target)
            {
                return true;
            }
        }

        return false;
    }

    // What the look found against what was seen before: the new ones seen, the gone ones lost, and the look kept.
    private void Compare(int row, Entity perceiver, int looked)
    {
        Entity[] before = _seen[row];
        int beforeCount = _seenCounts[row];
        for (int i = 0; i < looked; i++)
        {
            Entity target = _looked[i];
            if (IndexOf(before, beforeCount, target) < 0)
            {
                int targetRow = _perceivables.GetRow(target);
                Vector3 point = _proximity.GetPosition(target) + new Vector3(0, _heights[targetRow], 0);
                Append(ref _seenEvents, ref _seenEventCount, new PerceptionEvent(perceiver, target, point, _kinds[targetRow]));
            }
        }

        for (int i = 0; i < beforeCount; i++)
        {
            Entity target = before[i];
            if (IndexOf(_looked, looked, target) >= 0)
            {
                continue;
            }

            int targetRow = _perceivables.GetRow(target);
            Vector3 point = _proximity.GetPosition(target) + new Vector3(0, _heights[targetRow], 0);
            Append(ref _lostEvents, ref _lostEventCount, new PerceptionEvent(perceiver, target, point, _kinds[targetRow]));
        }

        if (before.Length < looked)
        {
            before = new Entity[Math.Max(4, looked * 2)];
            _seen[row] = before;
        }

        Array.Copy(_looked, before, looked);
        _seenCounts[row] = looked;
    }

    // A perceivable taken away while seen is lost by each perceiver that saw it, told at the next update.
    private void LoseEverywhere(Entity target, Vector3 point, Tag kind)
    {
        ReadOnlySpan<Entity> perceivers = _perceivers.Entities;
        for (int row = 0; row < perceivers.Length; row++)
        {
            Entity[] seen = _seen[row];
            int count = _seenCounts[row];
            int index = IndexOf(seen, count, target);
            if (index < 0)
            {
                continue;
            }

            seen[index] = seen[count - 1];
            _seenCounts[row] = count - 1;
            Append(ref _gone, ref _goneCount, new PerceptionEvent(perceivers[row], target, point, kind));
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int IndexOf(Entity[] entities, int count, Entity entity)
    {
        for (int i = 0; i < count; i++)
        {
            if (entities[i] == entity)
            {
                return i;
            }
        }

        return -1;
    }

    private int PerceiverRow(Entity entity)
    {
        int row = _perceivers.GetRow(entity);
        if (row < 0)
        {
            throw new ArgumentException("The entity is not a perceiver.", nameof(entity));
        }

        return row;
    }

    private int PerceivableRow(Entity entity)
    {
        int row = _perceivables.GetRow(entity);
        if (row < 0)
        {
            throw new ArgumentException("The entity is not perceivable.", nameof(entity));
        }

        return row;
    }

    private static void Append(ref PerceptionEvent[] events, ref int count, PerceptionEvent item)
    {
        if (count == events.Length)
        {
            Array.Resize(ref events, events.Length * 2);
        }

        events[count] = item;
        count++;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void GrowPerceivers()
    {
        int size = _descriptions.Length * 2;
        Array.Resize(ref _descriptions, size);
        Array.Resize(ref _nextLooks, size);
        Array.Resize(ref _seen, size);
        Array.Resize(ref _seenCounts, size);
    }

    private struct Noise
    {
        public Vector3 Point;
        public float Loudness;
        public Entity Source;
        public Tag Kind;
    }
}
