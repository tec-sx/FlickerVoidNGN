using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Engine.Graphics.Rendering.Lights;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Navigation;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Senses.Subjects;

/// <summary>
/// How each perceivable shows, worked out once for all who look at it: its light, movement, wear and the crowd about it, sampled
/// every so often while somebody looks, and never for those nobody does. Pattern: data-oriented table.
/// </summary>
public sealed class SubjectTable
{
    private const int MostCrowd = 8;

    /// <summary>As many samples as a frame takes; the rest wait their turn, showing as they did before.</summary>
    public const int SamplesPerFrame = 100;

    // One bit each in what a subject wears.
    internal const int MostWear = 64;

    // In seconds, between two samples of one subject.
    private const float SampleInterval = 0.25f;

    private readonly EntityMap _map = new EntityMap(64);
    private readonly Game _game;
    private readonly SensesSettings _settings;
    private readonly LightSampler _light;
    private readonly MarkList _marks;
    private readonly List<Entity> _watched = new List<Entity>();

    // Those whose sample is due but came after the frame's last, first come first.
    private readonly List<Entity> _waiting = new List<Entity>(64);
    private SubjectState[] _states = new SubjectState[64];
    private Vector3[] _places = new Vector3[64];
    private double[] _sampledAt = new double[64];
    private double[] _nextSamples = new double[64];
    private bool[] _waits = new bool[64];
    private LightingMood? _mood;
    private double _time;

    internal SubjectTable(Game game, SensesSettings settings, LightSampler light, MarkList marks)
    {
        _game = game;
        _settings = settings;
        _light = light;
        _marks = marks;
    }

    /// <summary>The samples taken in the last pass.</summary>
    public int Samples { get; private set; }

    /// <summary>How the subject shows; false for one nobody has looked at yet that is not watched.</summary>
    public bool TryGet(Entity subject, out SubjectState state)
    {
        int row = _map.GetRow(subject);
        if (row < 0)
        {
            state = default;
            return false;
        }

        state = _states[row];
        return true;
    }

    /// <summary>Has the subject sampled whether or not anybody looks, as the played character is for the interface.</summary>
    public void Watch(Entity subject, bool always)
    {
        bool watched = _watched.Contains(subject);
        if (always && !watched)
        {
            _watched.Add(subject);
        }
        else if (!always)
        {
            _watched.Remove(subject);
        }
    }

    /// <summary>How light a point is to a look, from 0 to 1.</summary>
    public float SampleLight(Vector3 point)
    {
        return _light.Sample(point, Entity.None);
    }

    /// <summary>How light the entity is, from its last sample when it has one.</summary>
    internal float GetLight(Entity entity)
    {
        SubjectState state;
        if (TryGet(entity, out state))
        {
            return state.Light;
        }

        if (!_game.Transforms.Has(entity))
        {
            return 0;
        }

        return _light.Sample(GetMiddle(entity), entity);
    }

    /// <summary>The point the eyes look for: the perceivable's height over its place.</summary>
    internal Vector3 GetMiddle(Entity entity)
    {
        Vector3 place = _game.Transforms.GetWorldPosition(entity);
        if (_game.Navigation.Perception.IsPerceivable(entity))
        {
            place.Y += _game.Navigation.Perception.GetHeight(entity);
        }

        return place;
    }

    internal void SetMood(LightingMood? mood)
    {
        _mood = mood;
    }

    /// <summary>How one of these clothes would show at the place, going this fast, were it there; it carries no marks.</summary>
    internal SubjectState Imagine(Vector3 place, float height, float speed, ulong wears)
    {
        SubjectState state = default;
        state.Light = SampleLight(place + new Vector3(0, height, 0));
        state.Move = GetMove(speed);
        SetWear(wears, ref state);
        state.Crowd = 1 / (1 + (_settings.CrowdWeight * CountCrowd(Entity.None, place)));
        state.Visibility = GetVisibility(in state);
        return state;
    }

    internal void Update(float seconds, LightingMood? mood)
    {
        _time += seconds;
        SetMood(mood);
        Samples = 0;
        SampleWaiting();
        for (int i = 0; i < _watched.Count; i++)
        {
            if (_game.Transforms.Has(_watched[i]))
            {
                Look(_watched[i]);
            }
        }
    }

    /// <summary>The state as somebody looks at it now, sampled again when its time came.</summary>
    internal ref readonly SubjectState Look(Entity subject)
    {
        int row = _map.GetRow(subject);
        if (row < 0)
        {
            row = Add(subject);
        }

        if (_nextSamples[row] <= _time && !_waits[row])
        {
            if (Samples < SamplesPerFrame)
            {
                SampleDue(row, subject);
            }
            else
            {
                _waits[row] = true;
                _waiting.Add(subject);
            }
        }

        return ref _states[row];
    }

    private void SampleWaiting()
    {
        int taken = 0;
        while (taken < _waiting.Count && Samples < SamplesPerFrame)
        {
            Entity subject = _waiting[taken];
            taken++;
            int row = _map.GetRow(subject);
            _waits[row] = false;
            if (_game.Transforms.Has(subject))
            {
                SampleDue(row, subject);
            }
        }

        _waiting.RemoveRange(0, taken);
    }

    private void SampleDue(int row, Entity subject)
    {
        bool isFirst = _sampledAt[row] < 0;
        Sample(row, subject);
        _nextSamples[row] += SampleInterval;
        if (isFirst || _nextSamples[row] <= _time)
        {
            // Looked at for the first time or again after a while: from here on at its own turn within the interval.
            float turn = 1 - ((row * 0.618034f) % 1);
            _nextSamples[row] = _time + (SampleInterval * turn);
        }
    }

    /// <summary>What it wears or carries changed, so the next look samples it.</summary>
    internal void Refresh(Entity subject)
    {
        int row = _map.GetRow(subject);
        if (row >= 0)
        {
            _nextSamples[row] = 0;
        }
    }

    internal void SetLoudness(Entity subject, float loudness)
    {
        int row = _map.GetRow(subject);
        if (row >= 0)
        {
            _states[row].Loudness = loudness;
        }
    }

    internal float GetNoiseWear(Entity entity)
    {
        float factor = 1;
        List<WearFactor> wear = _settings.Wear;
        for (int i = 0; i < wear.Count; i++)
        {
            if (_game.EntityTags.Has(entity, wear[i].Tag))
            {
                factor *= wear[i].Noise;
            }
        }

        return factor;
    }

    internal void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = 0; i < destroyed.Length; i++)
        {
            _watched.Remove(destroyed[i]);
            _waiting.Remove(destroyed[i]);
            int row;
            int moved;
            if (_map.Remove(destroyed[i], out row, out moved))
            {
                _states[row] = _states[moved];
                _places[row] = _places[moved];
                _sampledAt[row] = _sampledAt[moved];
                _nextSamples[row] = _nextSamples[moved];
                _waits[row] = _waits[moved];
            }
        }
    }

    private int Add(Entity subject)
    {
        int row = _map.Add(subject);
        if (row == _states.Length)
        {
            Array.Resize(ref _states, row * 2);
            Array.Resize(ref _places, row * 2);
            Array.Resize(ref _sampledAt, row * 2);
            Array.Resize(ref _nextSamples, row * 2);
            Array.Resize(ref _waits, row * 2);
        }

        _states[row] = default;
        _sampledAt[row] = -1;
        _nextSamples[row] = 0;
        _waits[row] = false;
        return row;
    }

    private void Sample(int row, Entity subject)
    {
        Samples++;
        ref SubjectState state = ref _states[row];
        Vector3 place = _game.Transforms.GetWorldPosition(subject);
        float speed = GetSpeed(row, subject, place);
        _places[row] = place;
        _sampledAt[row] = _time;
        if (speed < 0.05f)
        {
            state.Loudness = 0;
        }

        state.Light = _light.Sample(GetMiddle(subject), subject);
        state.Move = GetMove(speed);
        ReadWear(subject, ref state);
        state.Crowd = 1 / (1 + (_settings.CrowdWeight * CountCrowd(subject, place)));
        state.Marks = _marks.FindCarried(subject);
        state.Visibility = GetVisibility(in state);
    }

    private float GetVisibility(in SubjectState state)
    {
        float rain = 0;
        if (_mood is not null)
        {
            rain = _mood.Rain * _settings.RainSight;
        }

        return state.Light * state.Move * state.Wear * state.Crowd * (1 - rain);
    }

    // Its way since the last sample, or its walk's own speed when there was none lately.
    private float GetSpeed(int row, Entity subject, Vector3 place)
    {
        double since = _time - _sampledAt[row];
        if (_sampledAt[row] >= 0 && since > 0 && since < 2 * SampleInterval)
        {
            return Vector3.Distance(place, _places[row]) / (float)since;
        }

        NavigationManager navigation = _game.Navigation;
        if (navigation.Movers.Has(subject))
        {
            return navigation.Movers.GetSpeed(subject);
        }

        return 0;
    }

    private float GetMove(float speed)
    {
        if (speed <= _settings.WalkSpeed)
        {
            return float.Lerp(_settings.StillSight, 1, speed / _settings.WalkSpeed);
        }

        float run = Math.Min((speed - _settings.WalkSpeed) / (_settings.RunSpeed - _settings.WalkSpeed), 1);
        return float.Lerp(1, _settings.RunSight, run);
    }

    private void ReadWear(Entity subject, ref SubjectState state)
    {
        ulong wears = 0;
        List<WearFactor> wear = _settings.Wear;
        for (int i = 0; i < wear.Count; i++)
        {
            if (_game.EntityTags.Has(subject, wear[i].Tag))
            {
                wears |= 1ul << i;
            }
        }

        SetWear(wears, ref state);
    }

    // Bit i for the settings' piece i.
    private void SetWear(ulong wears, ref SubjectState state)
    {
        float sight = 1;
        float within = float.MaxValue;
        List<WearFactor> wear = _settings.Wear;
        for (int i = 0; i < wear.Count; i++)
        {
            if ((wears & (1ul << i)) != 0)
            {
                sight *= wear[i].Sight;
                within = Math.Min(within, wear[i].KnownWithin);
            }
        }

        state.Wear = Math.Clamp(sight, 0.25f, 2);
        state.KnownWithin = within;
    }

    private int CountCrowd(Entity subject, Vector3 place)
    {
        if (_settings.CrowdWeight <= 0 || _settings.CrowdRadius <= 0)
        {
            return 0;
        }

        Span<Entity> near = stackalloc Entity[MostCrowd + 1];
        int found = _game.Navigation.Proximity.FindNear(place, _settings.CrowdRadius, _settings.CrowdKind, near);
        int others = 0;
        for (int i = 0; i < found; i++)
        {
            if (near[i] != subject)
            {
                others++;
            }
        }

        return Math.Min(others, MostCrowd);
    }
}
