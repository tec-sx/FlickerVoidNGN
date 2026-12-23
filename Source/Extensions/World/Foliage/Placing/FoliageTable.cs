using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Mathematics;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Foliage.Plants;
using Straylight.Extensions.Terrain;
using Straylight.Extensions.Water;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Events;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Foliage.Placing;

/// <summary>
/// Every plant of the loaded scenes, in cells of 64 metres. What entities make grow (<see cref="FoliageSource"/>) is all that is kept of
/// a scene: a cell's plants are placed from it whenever something under or over them changed, each at the same place again, and
/// what play did to them is laid over by their names. Pattern: spatial grid.
/// </summary>
public sealed class FoliageTable
{
    private const int MostPlaces = 250000;
    private const int CellsAFrame = 4;
    private const int SourceKinds = 3;

    private readonly Game _game;
    private readonly PlantLibrary _library;
    private readonly TerrainTable? _terrain;
    private readonly WaterTable? _waters;
    private readonly GroundProbe _probe;
    private readonly FoliageBatches _batches;
    private readonly FoliageBodies _bodies;
    private readonly EventList<FoliageEvent> _events;
    private readonly LogCategory _log;
    private readonly ComponentTable<FoliageSource> _sources = new ComponentTable<FoliageSource>();
    private readonly Dictionary<long, FoliageCell> _cells = new Dictionary<long, FoliageCell>();
    private readonly List<FoliageCell> _dirty = new List<FoliageCell>();
    private readonly Dictionary<ulong, PlantStateType> _states = new Dictionary<ulong, PlantStateType>();

    // Where trunks lie whose plants no loaded scene has just now, or whose cell is not written yet.
    private readonly Dictionary<ulong, Transform> _lying = new Dictionary<ulong, Transform>();
    private readonly List<ulong> _gone = new List<ulong>();
    private readonly HashSet<string> _told = new HashSet<string>(StringComparer.Ordinal);
    private readonly List<Bounds> _changes = new List<Bounds>();
    private int _libraryVersion;
    private bool _forgets;

    internal FoliageTable(Game game, PlantLibrary library, TerrainTable? terrain, WaterTable? waters, EventList<FoliageEvent> events, LogCategory log)
    {
        _game = game;
        _library = library;
        _terrain = terrain;
        _waters = waters;
        _probe = new GroundProbe(game, terrain, waters);
        _batches = new FoliageBatches(game.Graphics);
        _bodies = new FoliageBodies(game);
        _events = events;
        _log = log;
    }

    /// <summary>Plants there are, felled ones among them.</summary>
    public int Count { get; private set; }

    /// <summary>Where plants came or went in the last frame.</summary>
    public ReadOnlySpan<Bounds> Changes
    {
        get
        {
            return CollectionsMarshal.AsSpan(_changes);
        }
    }

    internal ComponentTable<FoliageSource> Sources
    {
        get
        {
            return _sources;
        }
    }

    internal Dictionary<ulong, PlantStateType> States
    {
        get
        {
            return _states;
        }
    }

    /// <summary>The plants within a radius, the nearest first, as many as there is room for; those cleared away are not among them.</summary>
    public int FindNear(Vector3 point, float radius, Span<PlantHit> found)
    {
        return Find(point, radius, Tag.None, PlantStateType.Cleared, found);
    }

    public bool TryGet(PlantId plant, out PlantHit hit)
    {
        FoliageCell? cell;
        int row;
        if (!TryFindRow(plant, out cell, out row))
        {
            hit = default;
            return false;
        }

        hit = ToHit(in cell!.Plants[row]);
        return true;
    }

    /// <summary>The nearest standing plant of a species, or of any for none; or the nearest felled one.</summary>
    public bool TryGetNearest(Vector3 point, float radius, Tag species, bool felled, out PlantHit hit)
    {
        PlantStateType wanted = PlantStateType.Stands;
        if (felled)
        {
            wanted = PlantStateType.Felled;
        }

        hit = default;
        Span<PlantHit> found = new Span<PlantHit>(ref hit);
        return Find(point, radius, species, wanted, found) == 1;
    }

    public bool IsFelled(PlantId plant)
    {
        PlantStateType state;
        return _states.TryGetValue(plant.Value, out state) && state == PlantStateType.Felled;
    }

    /// <summary>Cuts a plant with a trunk down, away along a direction; false for one that isn't there, or has fallen already.</summary>
    public bool Fell(PlantId plant, Vector3 direction)
    {
        FoliageCell? cell;
        int row;
        if (!TryFindRow(plant, out cell, out row))
        {
            return false;
        }

        ref StandingPlant found = ref cell!.Plants[row];
        if (found.State != PlantStateType.Stands || found.Plant.File.IsTuft)
        {
            return false;
        }

        Vector3 level = new Vector3(direction.X, 0, direction.Z);
        if (level.LengthSquared() < 1e-6f)
        {
            level = Vector3.UnitX;
        }

        level = Vector3.Normalize(level);
        found.State = PlantStateType.Felled;
        _states[plant.Value] = PlantStateType.Felled;
        MarkDirty(cell, false);
        Entity trunk = Entity.None;
        if (found.Plant.File.FallsAsBody)
        {
            trunk = _bodies.Drop(in found, level);
        }

        Raise(FoliageEventType.Felled, in found, level, trunk);
        return true;
    }

    /// <summary>Takes away the plants without a trunk in a disc, of a species or of any; how many.</summary>
    public int Clear(Vector3 point, float radius, Tag species)
    {
        return Change(point, radius, species, true);
    }

    /// <summary>Lets what was felled or cleared in a disc stand again; how many.</summary>
    public int Regrow(Vector3 point, float radius)
    {
        return Change(point, radius, Tag.None, false);
    }

    /// <summary>What was painted into a file, while a scene that names it is loaded, and the entity it is on; null for none.</summary>
    public FoliageField? FindField(string path, out Entity entity)
    {
        ReadOnlySpan<FoliageSource> sources = _sources.Rows;
        for (int i = 0; i < sources.Length; i++)
        {
            FoliageField? field = sources[i].Field;
            if (field is not null && ResourcePath.Comparer.Equals(field.Path, path) && _game.Entities.IsAlive(_sources.Entities[i]))
            {
                entity = _sources.Entities[i];
                return field;
            }
        }

        entity = Entity.None;
        return null;
    }

    /// <summary>The rules of the entity's area or the palette of its field, in their order; none for an entity with neither.</summary>
    public ReadOnlySpan<PlantRule> GetRules(Entity entity)
    {
        int row;
        if (!_sources.TryGetRow(entity, out row))
        {
            return ReadOnlySpan<PlantRule>.Empty;
        }

        return _sources.Rows[row].Rules;
    }

    /// <summary>A cell of a field was given other copies: its plants are placed again.</summary>
    public void MarkPainted(int column, int row)
    {
        MarkCell(column, row);
    }

    internal GroundProbe Probe
    {
        get
        {
            return _probe;
        }
    }

    internal PlantLibrary Library
    {
        get
        {
            return _library;
        }
    }

    /// <summary>Whether a body is the trunks of a cell, on which nothing grows.</summary>
    internal bool IsTrunks(Entity body)
    {
        foreach (KeyValuePair<long, FoliageCell> cell in _cells)
        {
            if (cell.Value.Body == body)
            {
                return true;
            }
        }

        return false;
    }

    internal static int ToCell(float place)
    {
        return (int)MathF.Floor(place / FoliageCell.Size);
    }

    /// <summary>
    /// Finds what moved, places the dirty cells' plants again and writes them: some of them, at the frame's start, and all once its scenes
    /// have settled. With nothing changed it costs three looks.
    /// </summary>
    internal void Update(bool all)
    {
        if (!all)
        {
            _changes.Clear();
        }

        if (_forgets)
        {
            _forgets = false;
            WriteAll();
        }

        if (_library.Version != _libraryVersion)
        {
            _libraryVersion = _library.Version;
            foreach (KeyValuePair<long, FoliageCell> cell in _cells)
            {
                MarkDirty(cell.Value, true);
            }
        }

        if (_game.Direction is not null && _batches.SetLeafFall(_game.Direction.Mood.Current.LeafFall))
        {
            foreach (KeyValuePair<long, FoliageCell> cell in _cells)
            {
                _batches.Shade(cell.Value);
            }
        }

        FollowSources();
        if (_terrain is not null)
        {
            ReadOnlySpan<Bounds> grounds = _terrain.Changes;
            for (int i = 0; i < grounds.Length; i++)
            {
                MarkCells(grounds[i].Min, grounds[i].Max);
            }
        }

        if (_waters is not null && _waters.Changes.Length > 0)
        {
            ReadOnlySpan<Bounds> waters = _waters.Changes;
            for (int i = 0; i < waters.Length; i++)
            {
                // Plants at its shore ask how far it is.
                Vector3 beside = new Vector3(GroundProbe.ShoreRange);
                MarkCells(waters[i].Min - beside, waters[i].Max + beside);
            }
        }

        if (_dirty.Count == 0)
        {
            return;
        }

        int count = _dirty.Count;
        if (!all)
        {
            count = Math.Min(count, CellsAFrame);
        }

        PlaceDirty(count);
        TakeStrayTrunks();
        for (int i = 0; i < count; i++)
        {
            FoliageCell cell = _dirty[i];
            _batches.Write(cell);
            _bodies.Write(cell);
            LayTrunks(cell);
            cell.IsDirty = false;
            Vector3 corner = new Vector3(cell.Column * FoliageCell.Size, -10000, cell.Row * FoliageCell.Size);
            _changes.Add(new Bounds(corner, corner + new Vector3(FoliageCell.Size, 20000, FoliageCell.Size)));
            if (cell.Count == 0 && !IsReached(cell.Column, cell.Row))
            {
                // A scene that went leaves nothing behind; whatever reaches the place later makes it anew.
                _cells.Remove(FoliageCell.KeyOf(cell.Column, cell.Row));
            }
        }

        _dirty.RemoveRange(0, count);
    }

    /// <summary>The entity's plants go; the cells they stood in are written again.</summary>
    internal bool RemoveSource(Entity entity)
    {
        int row;
        if (!_sources.TryGetRow(entity, out row))
        {
            return false;
        }

        MarkSource(in _sources.Rows[row]);
        _sources.Remove(entity);
        return true;
    }

    /// <summary>The body a felled plant's trunk is, while one lies.</summary>
    internal bool TryGetTrunk(ulong plant, out Entity trunk)
    {
        return _bodies.Trunks.TryGetValue(plant, out trunk) && _game.Entities.IsAlive(trunk);
    }

    /// <summary>Nothing was ever felled or cleared, until a save says otherwise.</summary>
    internal void ForgetStates()
    {
        _states.Clear();
        _lying.Clear();
        _bodies.TakeTrunks();
        _forgets = true;
    }

    /// <summary>A felled plant's trunk lies there once its scene is loaded.</summary>
    internal void KeepLying(ulong plant, Vector3 position, Quaternion rotation)
    {
        Transform place = Transform.Identity;
        place.Position = position;
        place.Rotation = rotation;
        _lying[plant] = place;
    }

    // The nearest first; a wanted state of Cleared asks for every plant that was not cleared.
    private int Find(Vector3 point, float radius, Tag species, PlantStateType wanted, Span<PlantHit> found)
    {
        Span<float> distances = stackalloc float[Math.Min(found.Length, 64)];
        int most = distances.Length;
        int count = 0;
        int lastColumn = ToCell(point.X + radius);
        int lastRow = ToCell(point.Z + radius);
        for (int row = ToCell(point.Z - radius); row <= lastRow; row++)
        {
            for (int column = ToCell(point.X - radius); column <= lastColumn; column++)
            {
                FoliageCell? cell;
                if (!_cells.TryGetValue(FoliageCell.KeyOf(column, row), out cell))
                {
                    continue;
                }

                for (int i = 0; i < cell.Count; i++)
                {
                    ref StandingPlant plant = ref cell.Plants[i];
                    float distance = Vector3.DistanceSquared(plant.Position, point);
                    if (distance > radius * radius || !Matches(in plant, species, wanted))
                    {
                        continue;
                    }

                    int at = count;
                    while (at > 0 && distances[at - 1] > distance)
                    {
                        at--;
                    }

                    if (at == most)
                    {
                        continue;
                    }

                    count = Math.Min(count + 1, most);
                    for (int k = count - 1; k > at; k--)
                    {
                        distances[k] = distances[k - 1];
                        found[k] = found[k - 1];
                    }

                    distances[at] = distance;
                    found[at] = ToHit(in plant);
                }
            }
        }

        return count;
    }

    private bool Matches(in StandingPlant plant, Tag species, PlantStateType wanted)
    {
        if (wanted == PlantStateType.Cleared)
        {
            return plant.State != PlantStateType.Cleared;
        }

        return plant.State == wanted && (species.IsNone || _game.Tags.IsA(plant.Plant.Species, species));
    }

    // The trunks of felled plants the cell has again.
    private void LayTrunks(FoliageCell cell)
    {
        if (_lying.Count == 0)
        {
            return;
        }

        for (int i = 0; i < cell.Count; i++)
        {
            ref StandingPlant plant = ref cell.Plants[i];
            Transform place;
            if (plant.State == PlantStateType.Felled && _lying.Remove(plant.Id.Value, out place))
            {
                _bodies.Lay(plant.Id, plant.Plant, plant.Variant, plant.Scale, place.Position, place.Rotation);
            }
        }
    }

    // A trunk goes with the scene its plant went with, and comes back with it.
    private void TakeStrayTrunks()
    {
        _gone.Clear();
        foreach (KeyValuePair<ulong, Entity> trunk in _bodies.Trunks)
        {
            FoliageCell? cell;
            int row;
            PlantId plant = new PlantId(trunk.Key);
            if (!TryFindRow(plant, out cell, out row))
            {
                _gone.Add(trunk.Key);
            }
        }

        for (int i = 0; i < _gone.Count; i++)
        {
            Entity trunk;
            if (TryGetTrunk(_gone[i], out trunk))
            {
                Vector3 position = _game.Transforms.GetWorldPosition(trunk);
                Quaternion rotation = _game.Transforms.GetWorldRotation(trunk);
                KeepLying(_gone[i], position, rotation);
            }

            PlantId plant = new PlantId(_gone[i]);
            _bodies.TakeTrunk(plant);
        }
    }

    // The names of what was felled were set from a save.
    private void WriteAll()
    {
        foreach (KeyValuePair<long, FoliageCell> cell in _cells)
        {
            FoliageCell written = cell.Value;
            for (int i = 0; i < written.Count; i++)
            {
                ref StandingPlant plant = ref written.Plants[i];
                PlantStateType state;
                _states.TryGetValue(plant.Id.Value, out state);
                plant.State = state;
            }

            MarkDirty(written, false);
        }
    }

    private int Change(Vector3 point, float radius, Tag species, bool clears)
    {
        int changed = 0;
        int lastColumn = ToCell(point.X + radius);
        int lastRow = ToCell(point.Z + radius);
        for (int row = ToCell(point.Z - radius); row <= lastRow; row++)
        {
            for (int column = ToCell(point.X - radius); column <= lastColumn; column++)
            {
                FoliageCell? cell;
                if (!_cells.TryGetValue(FoliageCell.KeyOf(column, row), out cell))
                {
                    continue;
                }

                int before = changed;
                for (int i = 0; i < cell.Count; i++)
                {
                    ref StandingPlant plant = ref cell.Plants[i];
                    if ((plant.State == PlantStateType.Stands) != clears || Vector3.DistanceSquared(plant.Position, point) > radius * radius)
                    {
                        continue;
                    }

                    if (clears)
                    {
                        if (plant.Plant.File.Blocks || (!species.IsNone && !_game.Tags.IsA(plant.Plant.Species, species)))
                        {
                            continue;
                        }

                        plant.State = PlantStateType.Cleared;
                        _states[plant.Id.Value] = PlantStateType.Cleared;
                        Raise(FoliageEventType.Cleared, in plant, Vector3.Zero, Entity.None);
                    }
                    else
                    {
                        plant.State = PlantStateType.Stands;
                        _states.Remove(plant.Id.Value);
                        _bodies.TakeTrunk(plant.Id);
                        Raise(FoliageEventType.Regrown, in plant, Vector3.Zero, Entity.None);
                    }

                    changed++;
                }

                if (changed > before)
                {
                    MarkDirty(cell, false);
                }
            }
        }

        return changed;
    }

    private bool TryFindRow(PlantId plant, out FoliageCell? cell, out int row)
    {
        // The name is the place, so it names its cell; one on the border may have been rounded across it.
        float x = ((long)(plant.Value >> 32) - int.MaxValue) / 1000f;
        float z = ((long)(uint)plant.Value - int.MaxValue) / 1000f;
        for (int i = 0; i < 4; i++)
        {
            int column = ToCell(x + ((i & 1) * 2 - 1) * 0.001f);
            int down = ToCell(z + ((i >> 1) * 2 - 1) * 0.001f);
            if (!_cells.TryGetValue(FoliageCell.KeyOf(column, down), out cell))
            {
                continue;
            }

            for (row = 0; row < cell.Count; row++)
            {
                if (cell.Plants[row].Id == plant)
                {
                    return true;
                }
            }
        }

        cell = null;
        row = -1;
        return false;
    }

    private static PlantHit ToHit(in StandingPlant plant)
    {
        PlantHit hit = new PlantHit();
        hit.Plant = plant.Id;
        hit.Position = plant.Position;
        hit.Height = plant.Plant.File.Height * plant.Scale;
        hit.TrunkRadius = plant.Plant.File.Orders[0].Radius * plant.Scale;
        hit.Species = plant.Plant.Species;
        hit.IsFelled = plant.State == PlantStateType.Felled;
        return hit;
    }

    private void Raise(FoliageEventType type, in StandingPlant plant, Vector3 direction, Entity other)
    {
        FoliageEvent raised = new FoliageEvent();
        raised.Type = type;
        raised.Plant = plant.Id;
        raised.Species = plant.Plant.Species;
        raised.Position = plant.Position;
        raised.Direction = direction;
        raised.Height = plant.Plant.File.Height * plant.Scale;
        raised.Other = other;
        _events.Add(in raised);
    }

    private void FollowSources()
    {
        Span<FoliageSource> sources = _sources.Rows;
        ReadOnlySpan<Entity> entities = _sources.Entities;
        for (int i = 0; i < sources.Length; i++)
        {
            Matrix4x4 place = default;
            if (_game.Entities.IsActive(entities[i]))
            {
                place = _game.Transforms.GetWorld(entities[i]);
            }

            ref FoliageSource source = ref sources[i];
            if (place == source.Place)
            {
                continue;
            }

            MarkSource(in source);
            source.Place = place;
            MarkSource(in source);
        }
    }

    private void MarkSource(in FoliageSource source)
    {
        if (source.Place == default)
        {
            return;
        }

        if (source.Field is not null)
        {
            foreach (long cell in source.Field.Cells)
            {
                MarkCell((int)(cell >> 32), (int)cell);
            }

            return;
        }

        Vector3 reach = new Vector3(source.Reach);
        MarkCells(source.Place.Translation - reach, source.Place.Translation + reach);
    }

    // The cells of a box that hold plants, or that a source reaches, are placed again.
    private void MarkCells(Vector3 least, Vector3 most)
    {
        for (int row = ToCell(least.Z); row <= ToCell(most.Z); row++)
        {
            for (int column = ToCell(least.X); column <= ToCell(most.X); column++)
            {
                MarkCell(column, row);
            }
        }
    }

    private void MarkCell(int column, int row)
    {
        FoliageCell? cell;
        long key = FoliageCell.KeyOf(column, row);
        if (!_cells.TryGetValue(key, out cell))
        {
            if (!IsReached(column, row))
            {
                return;
            }

            cell = new FoliageCell(column, row);
            _cells[key] = cell;
        }

        MarkDirty(cell, true);
    }

    private bool IsReached(int column, int row)
    {
        ReadOnlySpan<FoliageSource> sources = _sources.Rows;
        for (int i = 0; i < sources.Length; i++)
        {
            if (Reaches(in sources[i], column, row))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Reaches(in FoliageSource source, int column, int row)
    {
        if (source.Place == default)
        {
            return false;
        }

        if (source.Field is not null)
        {
            return source.Field.Get(column, row).Length > 0;
        }

        float left = column * FoliageCell.Size;
        float top = row * FoliageCell.Size;
        float across = Math.Clamp(source.Place.M41, left, left + FoliageCell.Size) - source.Place.M41;
        float down = Math.Clamp(source.Place.M43, top, top + FoliageCell.Size) - source.Place.M43;
        return across * across + down * down <= source.Reach * source.Reach;
    }

    private void MarkDirty(FoliageCell cell, bool placed)
    {
        cell.IsPlaced |= placed;
        if (!cell.IsDirty)
        {
            cell.IsDirty = true;
            _dirty.Add(cell);
        }
    }

    // Rule by rule over all the cells, so a tree clears the grass across a cell's border too.
    private void PlaceDirty(int count)
    {
        bool any = false;
        for (int i = 0; i < count; i++)
        {
            FoliageCell cell = _dirty[i];
            if (cell.IsPlaced)
            {
                Count -= cell.Count;
                cell.Count = 0;
                cell.ClearerCount = 0;
                _bodies.Remove(cell);
                any = true;
            }
        }

        if (!any)
        {
            return;
        }

        ReadOnlySpan<FoliageSource> sources = _sources.Rows;
        for (int kind = 0; kind < SourceKinds; kind++)
        {
            for (int i = 0; i < sources.Length; i++)
            {
                if (KindOf(in sources[i]) == kind)
                {
                    PlaceSource(in sources[i], count);
                }
            }
        }

        for (int i = 0; i < count; i++)
        {
            if (_dirty[i].IsPlaced)
            {
                Count += _dirty[i].Count;
                _dirty[i].IsPlaced = false;
            }
        }
    }

    // What was set one by one comes first, then what was painted, then what grows by rule between them.
    private static int KindOf(in FoliageSource source)
    {
        if (source.IsSingle)
        {
            return 0;
        }

        if (source.Field is not null)
        {
            return 1;
        }

        return 2;
    }

    private void PlaceSource(in FoliageSource source, int count)
    {
        for (int rule = 0; rule < source.Rules.Length; rule++)
        {
            if (source.Rules[rule].Plant.Length == 0)
            {
                continue;
            }

            Plant plant = _library.Find(source.Rules[rule].Plant);
            for (int i = 0; i < count; i++)
            {
                FoliageCell cell = _dirty[i];
                if (!cell.IsPlaced || !Reaches(in source, cell.Column, cell.Row))
                {
                    continue;
                }

                if (source.IsSingle)
                {
                    PlaceSingle(in source, plant, cell);
                }
                else if (source.Field is not null)
                {
                    PlacePainted(in source, rule, plant, cell);
                }
                else
                {
                    PlaceRule(in source, in source.Rules[rule], plant, cell);
                }
            }
        }
    }

    private void PlaceSingle(in FoliageSource source, Plant plant, FoliageCell cell)
    {
        Vector3 place = source.Place.Translation;
        if (ToCell(place.X) != cell.Column || ToCell(place.Z) != cell.Row)
        {
            return;
        }

        PlantId id = PlantId.At(place.X, place.Z);
        int variant = source.Variant;
        if (variant < 0)
        {
            variant = (int)(ScatterLattice.Hash((uint)id.Value) >> 8);
        }

        float turn = MathF.Atan2(-source.Place.M13, source.Place.M11);
        Stand(cell, plant, id, place, turn, source.Scale, variant, 0, source.Rules[0].KeepsClear);
    }

    // The copies of one plant of a field; the terrain's own height carries those on it, so they follow it wherever it is sculpted to.
    private void PlacePainted(in FoliageSource source, int entry, Plant plant, FoliageCell cell)
    {
        ref readonly PlantRule rule = ref source.Rules[entry];
        ReadOnlySpan<FieldCopy> copies = source.Field!.Get(cell.Column, cell.Row);
        float spacing = rule.FindSpacing(plant);
        uint salt = ScatterLattice.SaltOf(rule.Plant, source.Seed);
        for (int i = 0; i < copies.Length; i++)
        {
            ref readonly FieldCopy copy = ref copies[i];
            if (copy.Entry != entry)
            {
                continue;
            }

            float x = copy.GetX(cell.Column);
            float z = copy.GetZ(cell.Row);
            if (!copy.IsByHand && IsKeptClear(cell, x, z))
            {
                continue;
            }

            float height = copy.Height;
            float ground;
            if (!copy.IsOnBody && _terrain is not null && _terrain.TryGetHeight(x, z, out ground))
            {
                height = ground;
            }

            PlantId id = PlantId.At(x, z);
            Vector3 position = new Vector3(x, height, z);
            float rank = ScatterLattice.FindThreshold(x, z, spacing, salt);
            Stand(cell, plant, id, position, copy.GetTurn(), copy.GetScale(), copy.Variant, rank, rule.KeepsClear);
        }
    }

    private void PlaceRule(in FoliageSource source, in PlantRule rule, Plant plant, FoliageCell cell)
    {
        float spacing = rule.FindSpacing(plant);
        int layer;
        if (!_probe.TryFindLayer(in rule, out layer))
        {
            Tell("'" + rule.Layer + "' is no layer of the ground, so nothing of " + rule.Plant + " grows on it.");
            return;
        }

        Vector2 scales = rule.FindScale(plant);
        uint salt = ScatterLattice.SaltOf(rule.Plant, source.Seed);
        float left = MathF.Max(cell.Column * FoliageCell.Size, source.Place.M41 - source.Reach);
        float right = MathF.Min((cell.Column + 1) * FoliageCell.Size, source.Place.M41 + source.Reach);
        float near = MathF.Max(cell.Row * FoliageCell.Size, source.Place.M43 - source.Reach);
        float far = MathF.Min((cell.Row + 1) * FoliageCell.Size, source.Place.M43 + source.Reach);
        int firstColumn = (int)MathF.Floor(left / spacing);
        int lastColumn = (int)MathF.Floor(right / spacing);
        int firstRow = (int)MathF.Floor(near / spacing);
        int lastRow = (int)MathF.Floor(far / spacing);
        if ((long)(lastColumn - firstColumn + 1) * (lastRow - firstRow + 1) > MostPlaces)
        {
            Tell(rule.Plant + " stands so close that a square of 64 metres holds over 250,000 of it, so none is placed.");
            return;
        }

        for (int row = firstRow; row <= lastRow; row++)
        {
            for (int column = firstColumn; column <= lastColumn; column++)
            {
                LatticePlace place = ScatterLattice.At(column, row, spacing, salt);
                if (place.Threshold >= rule.Density || ToCell(place.X) != cell.Column || ToCell(place.Z) != cell.Row || !source.Holds(place.X, place.Z))
                {
                    continue;
                }

                float density = rule.Density * rule.PassNoise(place.X, place.Z, salt);
                if (place.Threshold >= density || IsKeptClear(cell, place.X, place.Z))
                {
                    continue;
                }

                Vector3 position;
                Vector3 normal;
                float middle = source.Place.M42;
                if (!_probe.TryFind(place.X, place.Z, middle + source.Height, middle - source.Height, out position, out normal))
                {
                    continue;
                }

                density *= _probe.Pass(in rule, layer, position, normal);
                if (place.Threshold >= density)
                {
                    continue;
                }

                PlantId id = PlantId.At(place.X, place.Z);
                float scale = float.Lerp(scales.X, scales.Y, place.Size);
                Stand(cell, plant, id, position, place.Turn, scale, place.Pick, place.Threshold, rule.KeepsClear);
            }
        }
    }

    private void Stand(FoliageCell cell, Plant plant, PlantId id, Vector3 position, float turn, float scale, int variant, float rank, float keepsClear)
    {
        ref StandingPlant standing = ref cell.Add();
        standing.Id = id;
        standing.Position = position;
        standing.Turn = turn;
        standing.Scale = Math.Clamp(scale, FoliageBatches.LeastScale, FoliageBatches.MostScale);
        standing.Plant = plant;
        standing.Variant = (byte)(variant % plant.File.Variants);
        standing.Rank = rank;
        standing.KeepsClear = keepsClear;
        PlantStateType state;
        _states.TryGetValue(id.Value, out state);
        standing.State = state;
        if (keepsClear > 0)
        {
            cell.ClearerCount++;
        }
    }

    private bool IsKeptClear(FoliageCell home, float x, float z)
    {
        for (int row = home.Row - 1; row <= home.Row + 1; row++)
        {
            for (int column = home.Column - 1; column <= home.Column + 1; column++)
            {
                FoliageCell? cell = home;
                if ((column != home.Column || row != home.Row) && !_cells.TryGetValue(FoliageCell.KeyOf(column, row), out cell))
                {
                    continue;
                }

                int left = cell!.ClearerCount;
                for (int i = 0; i < cell.Count && left > 0; i++)
                {
                    ref StandingPlant plant = ref cell.Plants[i];
                    if (plant.KeepsClear <= 0)
                    {
                        continue;
                    }

                    left--;
                    float across = plant.Position.X - x;
                    float down = plant.Position.Z - z;
                    if (across * across + down * down < plant.KeepsClear * plant.KeepsClear)
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private void Tell(string text)
    {
        if (_told.Add(text))
        {
            _log.Write(LogLevel.Warning, text);
        }
    }
}
