using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Senses.Subjects;
using Straylight.Extensions.Terrain;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Events;
using Straylight.Framework.Physics;
using Straylight.Framework.Physics.Bodies;
using Straylight.Framework.Physics.Layers;
using Straylight.Framework.Physics.Triggers;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Senses.Hearing;

/// <summary>
/// The noises bodies make by themselves: a walker's step every stride, by its pace, the ground and what it wears, and the knock of a
/// loose thing that falls or is thrown. Each is a Framework noise, heard at its next update. Pattern: data-oriented table.
/// </summary>
public sealed class StepTable
{
    private const int MostFalls = 4;

    // The share of a walk's speed at and under which one sneaks.
    private const float SneakShare = 0.6f;

    // The speed of a knock that is as loud as they get, in metres a second.
    private const float LoudestImpact = 8;

    private static readonly LayerMask Ground = LayerMask.Of(PhysicsLayerType.Static).With(PhysicsLayerType.Moving);

    private readonly EntityMap _map = new EntityMap(16);
    private readonly Game _game;
    private readonly SensesSettings _settings;
    private readonly SubjectTable _subjects;
    private readonly EventList<StepEvent> _steps;
    private readonly Tag _surface;
    private readonly Tag _step;
    private readonly Tag _fall;
    private StepDescription[] _descriptions = new StepDescription[16];
    private float[] _walked = new float[16];
    private Vector3[] _places = new Vector3[16];
    private bool[] _stood = new bool[16];

    internal StepTable(Game game, SensesSettings settings, SubjectTable subjects, EventList<StepEvent> steps)
    {
        _game = game;
        _settings = settings;
        _subjects = subjects;
        _steps = steps;
        _surface = game.Tags.Declare("Surface");
        _step = game.Tags.Declare("Noise.Step");
        _fall = game.Tags.Declare("Noise.Fall");
    }

    /// <summary>The ground of a game with the Terrain extension, whose painted layers say what is stepped on.</summary>
    internal TerrainTable? Terrain { get; set; }

    public void Add(Entity walker, in StepDescription description)
    {
        int row = _map.GetRow(walker);
        if (row < 0)
        {
            row = _map.Add(walker);
            if (row == _descriptions.Length)
            {
                Array.Resize(ref _descriptions, row * 2);
                Array.Resize(ref _walked, row * 2);
                Array.Resize(ref _places, row * 2);
                Array.Resize(ref _stood, row * 2);
            }
        }

        _descriptions[row] = description;
        _walked[row] = 0;
        _stood[row] = false;
    }

    public bool Remove(Entity walker)
    {
        int row;
        int moved;
        if (!_map.Remove(walker, out row, out moved))
        {
            return false;
        }

        _descriptions[row] = _descriptions[moved];
        _walked[row] = _walked[moved];
        _places[row] = _places[moved];
        _stood[row] = _stood[moved];
        return true;
    }

    public bool Has(Entity walker)
    {
        return _map.Has(walker);
    }

    public StepDescription Get(Entity walker)
    {
        return _descriptions[_map.GetRow(walker)];
    }

    internal void Update(float seconds)
    {
        ReadOnlySpan<Entity> walkers = _map.Entities;
        for (int row = 0; row < walkers.Length; row++)
        {
            if (_game.Transforms.Has(walkers[row]))
            {
                Walk(row, walkers[row], seconds);
            }
        }

        Fall();
    }

    // A leap of more than two strides in a frame is no walk: it was put there.
    private void Walk(int row, Entity walker, float seconds)
    {
        Vector3 place = _game.Transforms.GetWorldPosition(walker);
        Vector3 way = place - _places[row];
        way.Y = 0;
        float distance = way.Length();
        float stride = _descriptions[row].Stride;
        bool isWalk = _stood[row] && distance < 2 * stride;
        _places[row] = place;
        _stood[row] = true;
        if (!isWalk || distance < 1e-4f)
        {
            return;
        }

        _walked[row] += distance;
        if (_walked[row] < stride)
        {
            return;
        }

        _walked[row] %= stride;
        float pace = GetPace(in _descriptions[row], distance / seconds);
        Step(walker, place, pace);
    }

    private void Step(Entity walker, Vector3 place, float pace)
    {
        Vector3 feet = place;
        if (_game.Navigation.Movers.Has(walker))
        {
            feet = _game.Navigation.Movers.GetGround(walker);
        }

        Tag ground;
        float loudness = pace * GetGround(feet, out ground) * _subjects.GetNoiseWear(walker);
        _game.Navigation.Perception.MakeNoise(feet, loudness, walker, _step);
        _subjects.SetLoudness(walker, loudness);
        StepEvent made = new StepEvent();
        made.Walker = walker;
        made.Point = feet;
        made.Ground = ground;
        made.Loudness = loudness;
        _steps.Add(in made);
    }

    /// <summary>How loud the ground at the feet makes a step, 1 for a plain one, and what it is.</summary>
    internal float GetGround(Vector3 feet, out Tag ground)
    {
        ground = FindGround(feet);
        return SensesSettings.Find(_settings.Grounds, _game.Tags, ground, 1);
    }

    internal float GetPace(in StepDescription step, float speed)
    {
        float sneak = _settings.WalkSpeed * SneakShare;
        if (speed <= _settings.WalkSpeed)
        {
            float walk = Math.Clamp((speed - sneak) / (_settings.WalkSpeed - sneak), 0, 1);
            return float.Lerp(step.SneakLoudness, step.WalkLoudness, walk);
        }

        float run = Math.Clamp((speed - _settings.WalkSpeed) / (_settings.RunSpeed - _settings.WalkSpeed), 0, 1);
        return float.Lerp(step.WalkLoudness, step.RunLoudness, run);
    }

    // A tile of the terrain answers by its painted layers, any other body by the tag it carries under Surface.
    private Tag FindGround(Vector3 feet)
    {
        Ray ray = new Ray(feet + new Vector3(0, 0.5f, 0), -Vector3.UnitY);
        RayHit hit;
        if (!_game.Physics.Raycast(in ray, 1.5f, Ground, out hit))
        {
            return Tag.None;
        }

        if (Terrain is not null && Terrain.IsTile(hit.Entity))
        {
            int layer;
            Tag surface;
            Terrain.TryGetSurface(feet.X, feet.Z, out layer, out surface);
            return surface;
        }

        ReadOnlySpan<Tag> tags = _game.EntityTags.Get(hit.Entity);
        for (int i = 0; i < tags.Length; i++)
        {
            if (_game.Tags.IsA(tags[i], _surface))
            {
                return tags[i];
            }
        }

        return Tag.None;
    }

    // The frame's fastest knocks of loose bodies, as many as it may have.
    private void Fall()
    {
        ReadOnlySpan<ContactEvent> contacts = _game.Physics.Contacts;
        Span<int> falls = stackalloc int[MostFalls];
        int count = 0;
        for (int i = 0; i < contacts.Length; i++)
        {
            ref readonly ContactEvent contact = ref contacts[i];
            if (!contact.Began || contact.Speed < _settings.ImpactSpeed || (!IsLoose(contact.A) && !IsLoose(contact.B)))
            {
                continue;
            }

            int at = count;
            while (at > 0 && contacts[falls[at - 1]].Speed < contact.Speed)
            {
                at--;
            }

            if (at == MostFalls)
            {
                continue;
            }

            int kept = Math.Min(count, MostFalls - 1);
            falls.Slice(at, kept - at).CopyTo(falls.Slice(at + 1));
            falls[at] = i;
            count = kept + 1;
        }

        for (int i = 0; i < count; i++)
        {
            ref readonly ContactEvent contact = ref contacts[falls[i]];
            float loudness = _settings.ImpactLoudness * MathF.Min(contact.Speed / LoudestImpact, 1);
            _game.Navigation.Perception.MakeNoise(contact.Point, loudness, Entity.None, _fall);
        }
    }

    private bool IsLoose(Entity entity)
    {
        return _game.Physics.HasBody(entity) && _game.Physics.GetKind(entity) == BodyKindType.Dynamic;
    }
}
