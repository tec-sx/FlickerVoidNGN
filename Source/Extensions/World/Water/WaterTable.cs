using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Graphics.Rendering.Lights;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Terrain;
using Straylight.Extensions.Water.Bodies;
using Straylight.Extensions.Water.Looks;
using Straylight.Extensions.Water.Waves;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics;

namespace Straylight.Extensions.Water;

/// <summary>
/// The bodies of water of the scene, and what the water is anywhere: the same surface that is drawn, waves and flow in it. What a body
/// is made of is baked off the main thread when it comes, moves or its ground changes; until then it is as it was.
/// </summary>
public sealed class WaterTable
{
    /// <summary>The most bodies a scene has; one of them may be the sea.</summary>
    public const int Capacity = WaterSurfaces.Capacity;

    // The ground rests so many seconds before a body over it is baked again.
    private const float QuietSeconds = 0.25f;

    // A river runs out into a body whose surface is no further from its end than this.
    private const float MouthReach = 0.6f;

    // A surface this little under a point is still taken for the one the point is at.
    private const float Under = 0.6f;

    // How fast the sea drifts before the wind, as a share of it.
    private const float DriftShare = 0.03f;

    private readonly Game _game;
    private readonly WaterLookLibrary _looks;
    private readonly WaterDrawing? _drawing;
    private readonly WaterGround _ground;
    private readonly WaterSounds _sounds;
    private readonly WaterMist _mist;
    private readonly LogCategory _log;
    private readonly List<WaterBody> _bodies = new List<WaterBody>();
    private readonly List<Bounds> _changes = new List<Bounds>();
    private readonly List<Bounds> _nextChanges = new List<Bounds>();
    private TerrainExtension? _terrain;
    private BedReader _reader;
    private int _looksVersion;
    private double _time;
    private float _wind;
    private Vector2 _windWay;
    private bool _toldCarve;

    internal WaterTable(Game game, WaterLookLibrary looks)
    {
        _game = game;
        _looks = looks;
        _log = game.Engine.Log.Category("Water");
        _reader = new BedReader(game, null);
        _ground = new WaterGround(game);
        _sounds = new WaterSounds(game, this);
        _mist = new WaterMist(game);
        if (game.Graphics is not null)
        {
            _drawing = new WaterDrawing(game);
        }
    }

    public int Count
    {
        get
        {
            return _bodies.Count;
        }
    }

    /// <summary>The boxes whose water changed since the last frame: a body came, went, moved or was baked again.</summary>
    public ReadOnlySpan<Bounds> Changes
    {
        get
        {
            return CollectionsMarshal.AsSpan(_changes);
        }
    }

    /// <summary>
    /// Adds a body at the entity's place; false when there are <see cref="Capacity"/>, or for a second sea. An entity that is one already
    /// gets the new shape, and is the water it was until that is baked.
    /// </summary>
    public bool Add(Entity entity, WaterShape shape)
    {
        int row;
        if (TryGetRow(entity, out row))
        {
            WaterBody there = _bodies[row];
            if (there.Shape.Type == shape.Type)
            {
                there.Shape = shape;
                there.Look = _looks.Find(shape.Look);
                there.IsChanged = true;
                return true;
            }

            Remove(entity);
        }

        // A scene loaded over another in the same frame finds its water still here, though its entities were destroyed.
        for (int i = _bodies.Count - 1; i >= 0; i--)
        {
            if (!_game.Entities.IsAlive(_bodies[i].Entity))
            {
                Remove(_bodies[i].Entity);
            }
        }

        bool full = _bodies.Count == Capacity;
        for (int i = 0; i < _bodies.Count; i++)
        {
            full = full || (shape.Type == WaterShapeType.Sea && _bodies[i].Shape.Type == WaterShapeType.Sea);
        }

        if (full)
        {
            return false;
        }

        _bodies.Add(new WaterBody(entity, shape, _looks.Find(shape.Look)));
        return true;
    }

    public bool Remove(Entity entity)
    {
        int row;
        if (!TryGetRow(entity, out row))
        {
            return false;
        }

        WaterBody body = _bodies[row];
        TakeAway(body);
        if (body.Job.IsBusy)
        {
            body.Job.Wait();
        }

        _bodies.RemoveAt(row);
        return true;
    }

    public bool TryGetRow(Entity entity, out int row)
    {
        for (int i = 0; i < _bodies.Count; i++)
        {
            if (_bodies[i].Entity == entity)
            {
                row = i;
                return true;
            }
        }

        row = -1;
        return false;
    }

    public Entity GetEntity(int row)
    {
        return _bodies[row].Entity;
    }

    public WaterShape GetShape(int row)
    {
        return _bodies[row].Shape;
    }

    public WaterLook GetLook(int row)
    {
        return _bodies[row].Look;
    }

    /// <summary>The box round the body's water; empty while its entity is inactive.</summary>
    public Bounds GetBounds(int row)
    {
        return _bodies[row].Box;
    }

    /// <summary>Whether the body's bed is known and nothing of it waits to be baked again.</summary>
    public bool IsBaked(int row)
    {
        WaterBody body = _bodies[row];
        return body.Bed is not null && !body.IsStale && !body.Job.IsBusy;
    }

    /// <summary>Moves the surface of a lake or the sea to a height, whatever its entity's; it is baked again and wakes what floats in it.</summary>
    public void SetLevel(Entity body, float level)
    {
        int row;
        if (!TryGetRow(body, out row) || _bodies[row].Shape.Type == WaterShapeType.River)
        {
            throw new ArgumentException("Only a lake or the sea has a level to move.", nameof(body));
        }

        WaterBody found = _bodies[row];
        found.Raised = level - _game.Transforms.GetWorldPosition(body).Y;
        LayOut(found, found.Place);
    }

    /// <summary>
    /// The water at a point, waves and flow in it; false where there is none. Of several over each other it is the lowest surface that is
    /// over the point, else the highest under it. Any thread may ask while no body comes, goes or is baked, as in the frame's Simulated.
    /// </summary>
    public bool TrySample(Vector3 point, out WaterSample sample)
    {
        return TrySample(point, 0, out sample);
    }

    /// <summary>
    /// The water at many points, and how many of them are in water. Waves shorter than twice the least length are left out, as something
    /// that long does not feel them.
    /// </summary>
    public int Sample(ReadOnlySpan<Vector3> points, float leastLength, Span<WaterSample> samples)
    {
        int wet = 0;
        for (int i = 0; i < points.Length; i++)
        {
            if (TrySample(points[i], leastLength, out samples[i]))
            {
                wet++;
            }
        }

        return wet;
    }

    /// <summary>The highest still surface over a place and how deep it is there, without waves: for planting, placing and paths.</summary>
    public bool TryGetLevel(float x, float z, out float level, out float depth)
    {
        level = 0;
        depth = 0;
        bool found = false;
        for (int i = 0; i < _bodies.Count; i++)
        {
            WaterPlace place;
            if (WaterQuery.TryFind(_bodies[i], x, z, out place) && place.Depth > 0 && (!found || place.Height > level))
            {
                level = place.Height;
                depth = place.Depth;
                found = true;
            }
        }

        return found;
    }

    /// <summary>Metres to the nearest waterline when it is within the range, below 0 in the water.</summary>
    public bool TryGetShoreDistance(float x, float z, float range, out float distance)
    {
        distance = float.MaxValue;
        for (int i = 0; i < _bodies.Count; i++)
        {
            float found;
            if (WaterQuery.TryGetShore(_bodies[i], x, z, out found))
            {
                distance = MathF.Min(distance, found);
            }
        }

        return MathF.Abs(distance) <= range;
    }

    internal ReadOnlySpan<WaterBody> Bodies
    {
        get
        {
            return CollectionsMarshal.AsSpan(_bodies);
        }
    }

    /// <summary>The wind the waves stand in, in metres a second.</summary>
    internal float Wind
    {
        get
        {
            return _wind;
        }
    }

    internal void Start(TerrainExtension? terrain)
    {
        _terrain = terrain;
        _reader = new BedReader(_game, terrain);
    }

    /// <summary>Lays out each body whose entity came, moved or went, before the Terrain makes its ground of what is cut into it.</summary>
    internal void Follow()
    {
        if (_looks.Version != _looksVersion)
        {
            _looksVersion = _looks.Version;
            for (int i = 0; i < _bodies.Count; i++)
            {
                _bodies[i].Look = _looks.Find(_bodies[i].Shape.Look);
                _bodies[i].IsChanged = true;
            }
        }

        for (int i = 0; i < _bodies.Count; i++)
        {
            WaterBody body = _bodies[i];
            Matrix4x4 place = default;
            if (_game.Entities.IsActive(body.Entity))
            {
                place = _game.Transforms.GetWorld(body.Entity);
            }

            if (place == body.Place && !body.IsChanged)
            {
                continue;
            }

            body.IsChanged = false;
            if (place == default)
            {
                TakeAway(body);
                continue;
            }

            LayOut(body, place);
        }
    }

    /// <summary>
    /// Takes what was baked and bakes what waits: rivers first, as lakes take in what runs into them. With <paramref name="atOnce"/> a
    /// body that was never baked is before the call returns, so a scene is never drawn or walked without its water.
    /// </summary>
    internal void Bake(float seconds, bool atOnce)
    {
        if (!atOnce)
        {
            FollowGround(seconds);
        }

        for (int pass = 0; pass < 2; pass++)
        {
            bool rivers = pass == 0;
            for (int i = 0; i < _bodies.Count; i++)
            {
                WaterBody body = _bodies[i];
                if (body.IsPresent && (body.Shape.Type == WaterShapeType.River) == rivers)
                {
                    TakeBaked(body);
                    bool now = atOnce && body.Bed is null;
                    if (body.IsStale && !body.Job.IsBusy && (now || (!atOnce && body.Quiet <= 0)))
                    {
                        StartBake(body);
                    }
                }
            }

            for (int i = 0; i < _bodies.Count && atOnce; i++)
            {
                WaterBody body = _bodies[i];
                if (body.Bed is null && body.Job.IsBusy)
                {
                    body.Job.Wait();
                }

                TakeBaked(body);
            }
        }
    }

    /// <summary>What changed since the last call becomes what <see cref="Changes"/> gives.</summary>
    internal void TurnChanges()
    {
        _changes.Clear();
        _changes.AddRange(_nextChanges);
        _nextChanges.Clear();
    }

    internal WaterGround Ground
    {
        get
        {
            return _ground;
        }
    }

    internal WaterSounds Sounds
    {
        get
        {
            return _sounds;
        }
    }

    /// <summary>The wind, the time and what of them the renderer reads.</summary>
    internal void Present(float seconds)
    {
        _time += seconds;
        if (_drawing is not null)
        {
            _time = _drawing.Time;
        }

        if (_game.Direction is not null)
        {
            LightingMood mood = _game.Direction.Mood.Current;
            _wind = mood.FogWindSpeed;
            Vector2 way = new Vector2(mood.FogWind.X, mood.FogWind.Z);
            _windWay = way.LengthSquared() > 1e-6f ? Vector2.Normalize(way) : Vector2.Zero;
        }

        for (int i = 0; i < _bodies.Count; i++)
        {
            WaterBody body = _bodies[i];
            body.Share = WaveFunction.WindShare(body.Look.Calm, body.Look.FullWind, _wind);
            if (_drawing is not null)
            {
                _drawing.Show(body, body.Share, body.Shape.Type == WaterShapeType.Sea ? _windWay * (_wind * DriftShare) : Vector2.Zero);
            }

            _mist.Update(body);
        }

        _sounds.Update();
    }

    internal void Dispose()
    {
        for (int i = _bodies.Count - 1; i >= 0; i--)
        {
            Remove(_bodies[i].Entity);
        }
    }

    private bool TrySample(Vector3 point, float leastLength, out WaterSample sample)
    {
        sample = new WaterSample();
        sample.Body = Entity.None;
        float time = WaveFunction.ToWaveTime(_time);
        bool found = false;
        for (int i = 0; i < _bodies.Count; i++)
        {
            WaterBody body = _bodies[i];
            WaterPlace place;
            if (!WaterQuery.TryFind(body, point.X, point.Z, out place) || place.Depth <= 0)
            {
                continue;
            }

            WaterSample here = WaterQuery.Sample(body, in place, new Vector2(point.X, point.Z), time, leastLength);
            if (body.Shape.Type == WaterShapeType.Sea)
            {
                Vector2 drift = _windWay * (_wind * DriftShare);
                here.Velocity += new Vector3(drift.X, 0, drift.Y);
            }

            bool over = here.Height > point.Y - Under;
            bool wasOver = found && sample.Height > point.Y - Under;
            bool better = !found || (over && !wasOver) || (over && here.Height < sample.Height) || (!over && !wasOver && here.Height > sample.Height);
            if (better)
            {
                sample = here;
                found = true;
            }
        }

        return found;
    }

    private void LayOut(WaterBody body, in Matrix4x4 place)
    {
        WaterShape shape = body.Shape;
        if (body.Box.Max != body.Box.Min)
        {
            _nextChanges.Add(body.Box);
        }

        body.Place = place;
        body.Level = place.Translation.Y + body.Raised;
        TerrainModifiers? modifiers = null;
        if (shape.Carves && _terrain is not null)
        {
            modifiers = _terrain.Modifiers;
        }
        else if (shape.Carves && !_toldCarve)
        {
            _toldCarve = true;
            _log.Write(LogLevel.Warning, "Water is told to cut its bed into the ground, but the game has no Terrain extension; it lies over what is there.");
        }

        if (modifiers is null)
        {
            Mend(body);
        }

        body.IsCut = modifiers is not null;
        if (shape.Type == WaterShapeType.River)
        {
            RiverCourse course = new RiverCourse(shape.Points, in place);
            body.NextCourse = course;
            body.Level = course.Middles[course.Count - 1].Y;
            body.Box = course.Box;
            body.Waves = WaveSet.MakeRipples(body.Look, AverageSpeed(course));
            if (modifiers is not null)
            {
                BedCarver.CutRiver(modifiers, body, course);
            }
        }
        else
        {
            WaterGrid grid = shape.Type == WaterShapeType.Sea ? WaterGrid.OfSea(shape.Shore, place.Translation) : WaterGrid.OfLake(shape.Outline, shape.Carves ? shape.Bank : 0, in place);
            body.NextGrid = grid;
            body.Box = grid.GetBox(body.Level, MathF.Max(body.Reach, 0.5f));
            float cell = shape.Type == WaterShapeType.Sea ? WaterDrawing.GetSeaCell(body.Look) : grid.Cell;
            body.Waves = WaveSet.Make(body.Look, shape.Heading, cell);
            if (modifiers is not null && shape.Type == WaterShapeType.Lake)
            {
                BedCarver.CutLake(modifiers, body, grid);
            }
        }

        if (body.Bed is null)
        {
            body.Course = body.NextCourse;
            body.Grid = body.NextGrid;
        }

        body.IsStale = true;
        body.Quiet = 0;
    }

    private static float AverageSpeed(RiverCourse course)
    {
        float sum = 0;
        for (int i = 0; i < course.Count; i++)
        {
            sum += course.Speeds[i];
        }

        return sum / course.Count;
    }

    // Bodies whose ground changed wait until it has rested a moment, and are baked again.
    private void FollowGround(float seconds)
    {
        PhysicsManager physics = _game.Physics;

        // A bed is made of what stands still, so what floats in it or drives by changes nothing.
        ReadOnlySpan<Bounds> surfaces = physics.SurfaceChanges.Slice(0, physics.SurfacesPlaced);
        ReadOnlySpan<Bounds> ground = ReadOnlySpan<Bounds>.Empty;
        if (_terrain is not null)
        {
            ground = _terrain.Table.Changes;
        }

        for (int i = 0; i < _bodies.Count; i++)
        {
            WaterBody body = _bodies[i];
            body.Quiet -= seconds;
            if (!body.IsPresent || body.Bed is null)
            {
                continue;
            }

            bool changed = Meets(ground, in body.Box);
            if (physics.StepCount > body.SeenStep)
            {
                changed = changed || Meets(surfaces, in body.Box);
            }

            if (changed)
            {
                body.IsStale = true;
                body.Quiet = QuietSeconds;
            }
        }
    }

    private static bool Meets(ReadOnlySpan<Bounds> boxes, in Bounds water)
    {
        for (int i = 0; i < boxes.Length; i++)
        {
            ref readonly Bounds box = ref boxes[i];
            bool beside = box.Max.X < water.Min.X || box.Min.X > water.Max.X || box.Max.Z < water.Min.Z || box.Min.Z > water.Max.Z;
            if (!beside)
            {
                return true;
            }
        }

        return false;
    }

    private void StartBake(WaterBody body)
    {
        WaterBakeJob job = body.Job;
        body.IsStale = false;
        body.SeenStep = _game.Physics.StepCount + 1;
        RiverMouth[] mouths = Array.Empty<RiverMouth>();
        if (body.Shape.Type != WaterShapeType.River)
        {
            mouths = FindMouths(body);
        }

        bool isSameBody = body.Bed is not null && job.Failure is null && job.Course == body.NextCourse && job.Grid == body.NextGrid && job.Level == body.Level;
        ReadOnlySpan<byte> into = MemoryMarshal.AsBytes(new ReadOnlySpan<RiverMouth>(mouths));
        ReadOnlySpan<byte> hadInto = MemoryMarshal.AsBytes(new ReadOnlySpan<RiverMouth>(job.Mouths));
        isSameBody = isSameBody && into.SequenceEqual(hadInto);
        job.Course = body.NextCourse;
        job.Grid = body.NextGrid;
        job.Level = body.Level;
        job.FoamLife = body.Look.Values.FoamLife;
        job.GroundlessDepth = body.Shape.Type == WaterShapeType.Sea ? WaterBed.Deep : body.Shape.Depth;
        job.Mouths = mouths;
        Vector3[] places = job.ReadPlaces();
        float[] heights = new float[places.Length];
        _reader.Read(in body.Box, places, heights);

        // The same bed again is the same water: plants at a shore stand up anew where it changed, and would have it baked for ever.
        bool isSameBed = heights.AsSpan().SequenceEqual(job.Heights);
        if (isSameBody && isSameBed)
        {
            return;
        }

        job.Heights = heights;
        job.IsTaken = false;
        _game.Engine.Threads.Start(job);
    }

    private void TakeBaked(WaterBody body)
    {
        WaterBakeJob job = body.Job;
        if (!job.IsDone || job.IsTaken)
        {
            return;
        }

        job.IsTaken = true;
        if (job.Failure is not null)
        {
            _log.Write(LogLevel.Error, "A body of water could not be baked.", job.Failure);
            return;
        }

        if (!body.IsPresent)
        {
            return;
        }

        body.Bed = job.Bed;
        body.Course = job.Course;
        body.Grid = job.Grid;
        _nextChanges.Add(body.Box);
        _ground.Cover(body);
        if (_drawing is not null)
        {
            _drawing.Take(body);
        }

        if (body.Course is null)
        {
            return;
        }

        // What it runs out into takes its current in.
        for (int i = 0; i < _bodies.Count; i++)
        {
            RiverMouth mouth;
            if (TryGetMouth(body, _bodies[i], out mouth))
            {
                _bodies[i].IsStale = true;
            }
        }
    }

    private RiverMouth[] FindMouths(WaterBody still)
    {
        List<RiverMouth> mouths = new List<RiverMouth>();
        for (int i = 0; i < _bodies.Count; i++)
        {
            RiverMouth mouth;
            if (TryGetMouth(_bodies[i], still, out mouth))
            {
                mouths.Add(mouth);
            }
        }

        return mouths.ToArray();
    }

    private static bool TryGetMouth(WaterBody river, WaterBody still, out RiverMouth mouth)
    {
        mouth = new RiverMouth();
        RiverCourse? course = river.Course;
        if (course is null || river.Bed is null || still.Grid is null || !still.IsPresent)
        {
            return false;
        }

        int last = course.Count - 1;
        Vector3 end = course.Middles[last];
        if (MathF.Abs(end.Y - still.Level) > MouthReach || !still.Grid.Find(end.X, end.Z, out _, out _))
        {
            return false;
        }

        mouth.Place = new Vector2(end.X, end.Z);
        mouth.Down = course.Downs[last];
        mouth.HalfWidth = course.HalfWidths[last];
        mouth.Speed = course.Speeds[last];
        float foam = 0;
        for (int row = 4; row < WaterBed.RiverRows - 4; row++)
        {
            foam += river.Bed.Foams[(row * river.Bed.Columns) + last] / (WaterBed.RiverRows - 8);
        }

        mouth.Foam = foam;
        return true;
    }

    private void TakeAway(WaterBody body)
    {
        if (!body.IsPresent)
        {
            return;
        }

        body.Place = default;
        body.Bed = null;
        _nextChanges.Add(body.Box);
        body.Box = default;
        _ground.Uncover(body);
        _sounds.Hush(body);
        _mist.Clear(body);
        Mend(body);
        if (_drawing is not null)
        {
            _drawing.Hide(body, Bodies);
        }
    }

    // Gives the ground back what the body's bed took of it.
    private void Mend(WaterBody body)
    {
        if (body.IsCut)
        {
            _terrain!.Modifiers.Remove(body.Entity);
            body.IsCut = false;
        }
    }
}
