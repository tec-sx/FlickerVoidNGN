using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;

using Straylight.Extensions.Architect.Making;
using Straylight.Extensions.Architect.Plans;
using Straylight.Extensions.Terrain;
using Straylight.Extensions.Terrain.Modifiers;
using Straylight.Framework;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Architect;

/// <summary>Sets the terrain level under the buildings that ask for it and opens it over their cellars, wherever a building stands; without the Terrain extension it does nothing.</summary>
internal sealed class BuildingGround
{
    private readonly Game _game;
    private readonly List<Bed> _beds = new List<Bed>();
    private readonly PlanOverlay _overlay = new PlanOverlay();
    private readonly List<Vector2> _points = new List<Vector2>();
    private readonly List<int> _sizes = new List<int>();
    private TerrainModifiers? _terrain;

    public BuildingGround(Game game)
    {
        _game = game;
    }

    /// <summary>Takes the terrain, if the game has one, once all its modules are loaded.</summary>
    public void Start()
    {
        TerrainExtension? terrain;
        _game.Modules.TryGet(out terrain);
        if (terrain is not null)
        {
            _terrain = terrain.Modifiers;
        }
    }

    /// <summary>Notes what a building made anew does to its ground; <paramref name="outlines"/> are the slabs of its ground storey.</summary>
    public void Change(Entity building, BuildingPlan plan, List<Vector2[]> outlines)
    {
        if (_terrain is null)
        {
            return;
        }

        int ground = plan.GetGround();
        bool hasCellar = ground > 0;
        Vector2[] rim = Array.Empty<Vector2>();
        if (hasCellar || plan.Site.Flatten)
        {
            rim = FindRim(outlines);
        }

        if (rim.Length < 3)
        {
            Forget(building);
            return;
        }

        Bed bed = new Bed(building, rim, plan.Storeys[ground].Level, hasCellar, plan.Site);
        for (int i = 0; i < _beds.Count; i++)
        {
            if (_beds[i].Building == building && _beds[i].IsSame(bed))
            {
                return;
            }
        }

        Forget(building);
        _beds.Add(bed);
    }

    /// <summary>Gives a building's ground back as it was.</summary>
    public void Forget(Entity building)
    {
        for (int i = 0; i < _beds.Count; i++)
        {
            if (_beds[i].Building == building)
            {
                _beds.RemoveAt(i);
                _terrain!.Remove(building);
                return;
            }
        }
    }

    /// <summary>Lays the ground under each building made anew or moved.</summary>
    public void Update()
    {
        Span<Bed> beds = CollectionsMarshal.AsSpan(_beds);
        for (int i = 0; i < beds.Length; i++)
        {
            Bed bed = beds[i];
            Vector3 position = _game.Transforms.GetWorldPosition(bed.Building);
            Quaternion rotation = _game.Transforms.GetWorldRotation(bed.Building);
            if (!bed.IsLaid || position != bed.Position || rotation != bed.Rotation)
            {
                bed.IsLaid = true;
                bed.Position = position;
                bed.Rotation = rotation;
                Lay(bed);
            }
        }
    }

    private void Lay(Bed bed)
    {
        int count = bed.Rim.Length;
        Span<Vector2> outline = stackalloc Vector2[TerrainModifiers.MostOutlinePoints];
        outline = outline.Slice(0, count);
        if (bed.HasCellar)
        {
            Place(bed, bed.Rim, outline);
            _terrain!.SetHole(bed.Building, outline);
        }

        if (!bed.Flatten)
        {
            return;
        }

        Span<float> margins = stackalloc float[count];
        margins.Fill(bed.Margin);
        Span<Vector2> grown = stackalloc Vector2[count];
        PlanGeometry.Offset(bed.Rim, margins, grown);
        Place(bed, grown, outline);
        float height = bed.Position.Y + bed.Level - bed.Step;
        _terrain!.SetArea(bed.Building, outline, height, bed.Bank, TerrainModifierModeType.Set);
        _terrain.SetLayer(bed.Building, bed.Layer);
    }

    private static void Place(Bed bed, ReadOnlySpan<Vector2> points, Span<Vector2> placed)
    {
        for (int i = 0; i < points.Length; i++)
        {
            Vector3 point = new Vector3(points[i].X, 0, points[i].Y);
            Vector3 turned = Vector3.Transform(point, bed.Rotation);
            placed[i] = new Vector2(turned.X + bed.Position.X, turned.Z + bed.Position.Z);
        }
    }

    // The outer rim of the slabs together, the largest where they lie apart, of no more points than the terrain takes.
    private Vector2[] FindRim(List<Vector2[]> outlines)
    {
        _overlay.Clear();
        for (int i = 0; i < outlines.Count; i++)
        {
            _overlay.AddLoop(outlines[i], 0);
        }

        _overlay.Build();
        _overlay.GetOutlines(1, 0, _points, _sizes);
        ReadOnlySpan<Vector2> all = CollectionsMarshal.AsSpan(_points);
        ReadOnlySpan<Vector2> found = ReadOnlySpan<Vector2>.Empty;
        float largest = 0;
        int first = 0;
        for (int i = 0; i < _sizes.Count; i++)
        {
            ReadOnlySpan<Vector2> rim = all.Slice(first, _sizes[i]);
            first += _sizes[i];
            float area = PlanGeometry.SignedArea(rim);
            if (area > largest)
            {
                largest = area;
                found = rim;
            }
        }

        int most = TerrainModifiers.MostOutlinePoints;
        int step = (found.Length + most - 1) / most;
        if (step <= 1)
        {
            return found.ToArray();
        }

        Vector2[] thinned = new Vector2[found.Length / step];
        for (int i = 0; i < thinned.Length; i++)
        {
            thinned[i] = found[i * step];
        }

        return thinned;
    }

    /// <summary>The ground under one building, in the building's own space, and where it was laid last.</summary>
    private sealed class Bed
    {
        public readonly Entity Building;
        public readonly Vector2[] Rim;
        public readonly float Level;
        public readonly bool HasCellar;
        public readonly bool Flatten;
        public readonly float Margin;
        public readonly float Bank;
        public readonly float Step;
        public readonly string Layer;
        public bool IsLaid;
        public Vector3 Position;
        public Quaternion Rotation;

        public Bed(Entity building, Vector2[] rim, float level, bool hasCellar, PlanSite site)
        {
            Building = building;
            Rim = rim;
            Level = level;
            HasCellar = hasCellar;
            Flatten = site.Flatten;
            Margin = site.Margin;
            Bank = site.Bank;
            Step = site.Step;
            Layer = site.Layer;
        }

        public bool IsSame(Bed other)
        {
            bool sameSite = Flatten == other.Flatten && Margin == other.Margin && Bank == other.Bank && Step == other.Step && Layer == other.Layer;
            return sameSite && Level == other.Level && HasCellar == other.HasCellar && Rim.AsSpan().SequenceEqual(other.Rim);
        }
    }
}
