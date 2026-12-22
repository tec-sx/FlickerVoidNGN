using System;
using System.Numerics;
using Straylight.Engine.Managers.Graphics.Cameras;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Presentation.Direction.Cameras;

/// <summary>
/// Cameras on entities: each sees from where its entity is in the world, kept inside its limits, then shaken and punched in the
/// picture only, never moving its entity. A shake has a strength from 0 to 1 that dies away over its seconds and moves the picture
/// by its square; a stronger shake takes over a weaker one. Zoom shows the picture larger (2 shows half as much); a punch is a short
/// zoom in and back. Each frame makes every camera's shown pose and projection. Pattern: data-oriented table.
/// </summary>
public sealed class CameraTable
{
    /// <summary>The least and most a camera zooms; a zoom outside them is held at them.</summary>
    public const float LeastZoom = 0.01f;
    public const float MostZoom = 100;

    private const float Degrees = MathF.PI / 180;

    // The shake's fast wave turns 2.3 times as its slow one turns once, so both are where they began after 10 turns of the slow one.
    private const float ShakeTurns = 10;

    // Each channel's two waves start apart by these phases (its number times 1.7 and 4.1 radians), kept as sines and cosines so a
    // frame takes the sine and cosine of the two waves once for every channel.
    private static readonly float[] SlowPhaseSines = MakePhases(1.7f, false);
    private static readonly float[] SlowPhaseCosines = MakePhases(1.7f, true);
    private static readonly float[] FastPhaseSines = MakePhases(4.1f, false);
    private static readonly float[] FastPhaseCosines = MakePhases(4.1f, true);

    private readonly EntityMap _map = new EntityMap(4);
    private readonly TransformManager _transforms;
    private CameraDescription[] _descriptions;
    private float[] _zooms;
    private bool[] _zoomed;
    private float[] _shakeStrengths;
    private float[] _shakeSeconds;
    private float[] _shakeAges;
    private float[] _shakeClocks;
    private float[] _punchAmounts;
    private float[] _punchAges;
    private Vector3[] _positions;
    private Quaternion[] _rotations;
    private CameraProjection[] _projections;
    private bool[] _armed;
    private Vector3[] _armPositions;
    private Quaternion[] _armRotations;

    public CameraTable(TransformManager transforms)
    {
        _transforms = transforms;
        int capacity = _map.Capacity;
        _descriptions = new CameraDescription[capacity];
        _zooms = new float[capacity];
        _zoomed = new bool[capacity];
        _shakeStrengths = new float[capacity];
        _shakeSeconds = new float[capacity];
        _shakeAges = new float[capacity];
        _shakeClocks = new float[capacity];
        _punchAmounts = new float[capacity];
        _punchAges = new float[capacity];
        _positions = new Vector3[capacity];
        _rotations = new Quaternion[capacity];
        _projections = new CameraProjection[capacity];
        _armed = new bool[capacity];
        _armPositions = new Vector3[capacity];
        _armRotations = new Quaternion[capacity];
    }

    public int Count
    {
        get
        {
            return _map.Count;
        }
    }

    public ReadOnlySpan<Entity> Entities
    {
        get
        {
            return _map.Entities;
        }
    }

    /// <summary>Makes the entity a camera, or makes it again; it needs a place, which it sees from.</summary>
    public void Add(Entity entity, in CameraDescription description)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            row = _map.Add(entity);
            if (row == _descriptions.Length)
            {
                Grow();
            }
        }

        _descriptions[row] = description;
        if (_descriptions[row].Lens is null)
        {
            _descriptions[row].Lens = "";
        }

        _zooms[row] = 1;
        _zoomed[row] = false;
        _shakeStrengths[row] = 0;
        _shakeSeconds[row] = 0;
        _shakeAges[row] = 0;
        _shakeClocks[row] = 0;
        _punchAmounts[row] = 0;
        _punchAges[row] = -1;
        _projections[row] = description.Projection;
        _armed[row] = false;
        _positions[row] = _transforms.GetWorldPosition(entity);
        _rotations[row] = _transforms.GetWorldRotation(entity);
    }

    public bool Has(Entity entity)
    {
        return _map.Has(entity);
    }

    /// <summary>Where an arm holds the camera this frame, in place of its entity's own place, which is the arm's origin.</summary>
    internal void SetArmPose(Entity entity, Vector3 position, Quaternion rotation)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            return;
        }

        _armed[row] = true;
        _armPositions[row] = position;
        _armRotations[row] = rotation;
    }

    /// <summary>The camera is seen from its entity's place again, as when its arm goes.</summary>
    internal void ClearArmPose(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row >= 0)
        {
            _armed[row] = false;
        }
    }

    public void Remove(Entity entity)
    {
        int row;
        int moved;
        if (_map.Remove(entity, out row, out moved))
        {
            MoveRow(moved, row);
        }
    }

    public void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = 0; i < destroyed.Length; i++)
        {
            Remove(destroyed[i]);
        }
    }

    public ref readonly CameraDescription GetDescription(Entity entity)
    {
        int row = GetRowOf(entity);
        return ref _descriptions[row];
    }

    /// <summary>How the camera sees as it was made, before zoom and punch.</summary>
    public CameraProjection GetProjection(Entity entity)
    {
        int row = GetRowOf(entity);
        return _descriptions[row].Projection;
    }

    public void SetProjection(Entity entity, in CameraProjection projection)
    {
        int row = GetRowOf(entity);
        _descriptions[row].Projection = projection;
        _projections[row] = projection;
    }

    public string GetLens(Entity entity)
    {
        int row = GetRowOf(entity);
        return _descriptions[row].Lens;
    }

    public void SetLens(Entity entity, string lens)
    {
        int row = GetRowOf(entity);
        _descriptions[row].Lens = lens;
    }

    /// <summary>How much larger it shows the picture; 1 as it was made.</summary>
    public float GetZoom(Entity entity)
    {
        int row = GetRowOf(entity);
        return _zooms[row];
    }

    /// <summary>Shows the picture larger by the zoom, from the next frame; saved once set. One that is not a number changes nothing.</summary>
    public void SetZoom(Entity entity, float zoom)
    {
        int row = GetRowOf(entity);
        if (!Finite.Is(zoom))
        {
            return;
        }

        _zooms[row] = Math.Clamp(zoom, LeastZoom, MostZoom);
        _zoomed[row] = true;
    }

    /// <summary>Shakes the camera with a strength from 0 to 1 dying away over the seconds, unless it shakes harder already.</summary>
    public void Shake(Entity entity, float strength, float seconds)
    {
        int row = _map.GetRow(entity);
        if (row < 0 || seconds <= 0)
        {
            return;
        }

        strength = Math.Clamp(strength, 0, 1);
        float now = GetShakeOf(row);
        if (strength < now)
        {
            return;
        }

        _shakeStrengths[row] = strength;
        _shakeSeconds[row] = seconds;
        _shakeAges[row] = 0;
    }

    /// <summary>The strength it shakes with now, its constant shake at least.</summary>
    public float GetShake(Entity entity)
    {
        int row = GetRowOf(entity);
        return GetShakeOf(row);
    }

    /// <summary>A punch by the camera's own amount.</summary>
    public void Punch(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            return;
        }

        _punchAmounts[row] = _descriptions[row].PunchAmount;
        _punchAges[row] = 0;
    }

    /// <summary>A short zoom in by the amount (0.12 shows the picture 12% larger at its top) and back.</summary>
    public void Punch(Entity entity, float amount)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            return;
        }

        _punchAmounts[row] = amount;
        _punchAges[row] = 0;
    }

    public Vector3 GetShownPosition(Entity entity)
    {
        int row = GetRowOf(entity);
        return _positions[row];
    }

    public Quaternion GetShownRotation(Entity entity)
    {
        int row = GetRowOf(entity);
        return _rotations[row];
    }

    /// <summary>How it sees this frame, with its zoom and punch.</summary>
    public CameraProjection GetShownProjection(Entity entity)
    {
        int row = GetRowOf(entity);
        return _projections[row];
    }

    /// <summary>The camera a view draws from this frame.</summary>
    public CameraSetup GetSetup(Entity entity)
    {
        int row = GetRowOf(entity);
        return CameraSetup.FromPose(in _projections[row], _positions[row], _rotations[row]);
    }

    /// <summary>Whether the zoom was set since the camera was made, so a save keeps it.</summary>
    internal bool WasZoomed(Entity entity)
    {
        int row = GetRowOf(entity);
        return _zoomed[row];
    }

    /// <summary>
    /// Once a frame after the movers: every camera's shown pose from its place in the world and its limits, shaken; its projection
    /// zoomed and punched. Shakes and punches age by the game's seconds, so they hold while it is paused.
    /// </summary>
    internal void Update(float seconds)
    {
        ReadOnlySpan<Entity> entities = _map.Entities;
        for (int row = 0; row < entities.Length; row++)
        {
            ref readonly CameraDescription description = ref _descriptions[row];
            Vector3 position;
            Quaternion rotation;
            if (_armed[row])
            {
                position = _armPositions[row];
                rotation = _armRotations[row];
            }
            else
            {
                position = _transforms.GetWorldPosition(entities[row]);
                rotation = _transforms.GetWorldRotation(entities[row]);
            }

            if (description.HasLimits)
            {
                position = Vector3.Clamp(position, description.LimitMin, description.LimitMax);
            }

            _shakeAges[row] += seconds;
            _shakeClocks[row] = (_shakeClocks[row] + (seconds * description.ShakeFrequency)) % ShakeTurns;
            float strength = GetShakeOf(row);
            if (strength > 0)
            {
                float amount = strength * strength;
                float slow = _shakeClocks[row] * 2 * MathF.PI;
                float fast = slow * 2.3f;
                float slowSine = MathF.Sin(slow);
                float slowCosine = MathF.Cos(slow);
                float fastSine = MathF.Sin(fast);
                float fastCosine = MathF.Cos(fast);
                float across = Wave(slowSine, slowCosine, fastSine, fastCosine, 0) * description.ShakePosition * amount;
                float up = Wave(slowSine, slowCosine, fastSine, fastCosine, 1) * description.ShakePosition * amount;
                float turn = description.ShakeRotation * amount * Degrees;
                float yaw = Wave(slowSine, slowCosine, fastSine, fastCosine, 2) * turn;
                float pitch = Wave(slowSine, slowCosine, fastSine, fastCosine, 3) * turn;
                float roll = Wave(slowSine, slowCosine, fastSine, fastCosine, 4) * turn;
                Vector3 offset = new Vector3(across, up, 0);
                position += Vector3.Transform(offset, rotation);
                Quaternion shaken = Quaternion.CreateFromYawPitchRoll(yaw, pitch, roll);
                rotation = Quaternion.Normalize(rotation * shaken);
            }
            else if (_shakeSeconds[row] > 0)
            {
                _shakeSeconds[row] = 0;
                _shakeStrengths[row] = 0;
            }

            float zoom = _zooms[row];
            if (_punchAges[row] >= 0)
            {
                _punchAges[row] += seconds;
                float envelope = GetPunch(_punchAges[row], description.PunchAttack, description.PunchRelease);
                if (envelope <= 0 && _punchAges[row] > description.PunchAttack)
                {
                    _punchAges[row] = -1;
                }
                else
                {
                    zoom *= 1 + (_punchAmounts[row] * envelope);
                }
            }

            _positions[row] = position;
            _rotations[row] = rotation;
            _projections[row] = Zoom(in description.Projection, zoom);
        }
    }

    private static CameraProjection Zoom(in CameraProjection projection, float zoom)
    {
        if (zoom == 1)
        {
            return projection;
        }

        CameraProjection zoomed = projection;
        if (projection.Kind == ProjectionKind.Orthographic)
        {
            zoomed.OrthographicHeight = projection.OrthographicHeight / zoom;
            return zoomed;
        }

        float half = MathF.Tan(projection.FieldOfView * 0.5f * Degrees) / zoom;
        zoomed.FieldOfView = 2 * MathF.Atan(half) / Degrees;
        return zoomed;
    }

    // Two waves of unrelated speeds a channel, at most 1 apart from 0: smooth, never repeating soon, and the same on every machine.
    // Each is the sine of the wave's angle plus the channel's phase, by the sum of angles.
    private static float Wave(float slowSine, float slowCosine, float fastSine, float fastCosine, int channel)
    {
        float first = (slowSine * SlowPhaseCosines[channel]) + (slowCosine * SlowPhaseSines[channel]);
        float second = (fastSine * FastPhaseCosines[channel]) + (fastCosine * FastPhaseSines[channel]);
        return (first * 0.6f) + (second * 0.4f);
    }

    private static float[] MakePhases(float step, bool cosines)
    {
        float[] phases = new float[5];
        for (int channel = 0; channel < phases.Length; channel++)
        {
            float phase = channel * step;
            phases[channel] = MathF.Sin(phase);
            if (cosines)
            {
                phases[channel] = MathF.Cos(phase);
            }
        }

        return phases;
    }

    // Up over the attack and down over the release, eased at both ends.
    private static float GetPunch(float age, float attack, float release)
    {
        if (age < attack)
        {
            float rising = age / attack;
            return rising * rising * (3 - (2 * rising));
        }

        float falling = (age - attack) / release;
        if (falling >= 1)
        {
            return 0;
        }

        return 1 - (falling * falling * (3 - (2 * falling)));
    }

    private float GetShakeOf(int row)
    {
        float strength = _descriptions[row].ShakeConstant;
        float seconds = _shakeSeconds[row];
        float age = _shakeAges[row];
        if (seconds > 0 && age < seconds)
        {
            float left = 1 - (age / seconds);
            float shake = _shakeStrengths[row] * MathF.Pow(left, _descriptions[row].ShakeFalloff);
            strength = MathF.Max(strength, shake);
        }

        return strength;
    }

    private int GetRowOf(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            throw new InvalidOperationException("The entity is no camera.");
        }

        return row;
    }

    private void MoveRow(int from, int to)
    {
        if (from != to)
        {
            _descriptions[to] = _descriptions[from];
            _zooms[to] = _zooms[from];
            _zoomed[to] = _zoomed[from];
            _shakeStrengths[to] = _shakeStrengths[from];
            _shakeSeconds[to] = _shakeSeconds[from];
            _shakeAges[to] = _shakeAges[from];
            _shakeClocks[to] = _shakeClocks[from];
            _punchAmounts[to] = _punchAmounts[from];
            _punchAges[to] = _punchAges[from];
            _positions[to] = _positions[from];
            _rotations[to] = _rotations[from];
            _projections[to] = _projections[from];
            _armed[to] = _armed[from];
            _armPositions[to] = _armPositions[from];
            _armRotations[to] = _armRotations[from];
        }

        _descriptions[from] = default;
    }

    private void Grow()
    {
        int size = _descriptions.Length * 2;
        Array.Resize(ref _descriptions, size);
        Array.Resize(ref _zooms, size);
        Array.Resize(ref _zoomed, size);
        Array.Resize(ref _shakeStrengths, size);
        Array.Resize(ref _shakeSeconds, size);
        Array.Resize(ref _shakeAges, size);
        Array.Resize(ref _shakeClocks, size);
        Array.Resize(ref _punchAmounts, size);
        Array.Resize(ref _punchAges, size);
        Array.Resize(ref _positions, size);
        Array.Resize(ref _rotations, size);
        Array.Resize(ref _projections, size);
        Array.Resize(ref _armed, size);
        Array.Resize(ref _armPositions, size);
        Array.Resize(ref _armRotations, size);
    }
}
