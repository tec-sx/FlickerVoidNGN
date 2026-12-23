using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Straylight.Extensions.Foliage.Plants;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Foliage.Placing;

/// <summary>
/// Paints plants into a <see cref="FoliageField"/> and takes them out again. It lays on the lattice the scatters stand on, so holding it
/// still adds nothing, going over a place with more strength adds the plants between, and thinning leaves what less strength had laid.
/// </summary>
public sealed class FieldBrush
{
    /// <summary>How far over and under the brush's middle its ground is looked for, at the least.</summary>
    private const float LeastReach = 4;

    private readonly FoliageTable _table;
    private readonly List<FieldCopy> _laid = new List<FieldCopy>();

    internal FieldBrush(FoliageTable table)
    {
        _table = table;
    }

    /// <summary>The metres between plants of a palette's entry, for the marks of a brush.</summary>
    public float FindSpacing(in PlantRule rule)
    {
        return rule.FindSpacing(_table.Library.Find(rule.Plant));
    }

    /// <summary>The least and most scale of plants of a palette's entry.</summary>
    public Vector2 FindScale(in PlantRule rule)
    {
        return rule.FindScale(_table.Library.Find(rule.Plant));
    }

    /// <summary>How high the entry's plant is at a scale of 1.</summary>
    public float FindHeight(in PlantRule rule)
    {
        return _table.Library.Find(rule.Plant).Height;
    }

    /// <summary>How far the entry's plant reaches from its middle at a scale of 1.</summary>
    public float FindRadius(in PlantRule rule)
    {
        return _table.Library.Find(rule.Plant).Radius;
    }

    /// <summary>
    /// Lays an entry of the palette in a disc, as close as its density times the strength, which falls away over the falloff's share of the
    /// radius, and only where its rule lets it grow when it is followed; how many came.
    /// </summary>
    public int Paint(FoliageField field, in PlantRule rule, int entry, Vector3 point, float radius, float strength, float falloff, bool followsRule)
    {
        Plant plant = _table.Library.Find(rule.Plant);
        float spacing = rule.FindSpacing(plant);
        Vector2 scales = rule.FindScale(plant);
        uint salt = ScatterLattice.SaltOf(rule.Plant, 0);
        int layer;
        if (!_table.Probe.TryFindLayer(in rule, out layer) && followsRule)
        {
            return 0;
        }

        int laid = 0;
        for (int row = FoliageField.FindCell(point.Z - radius); row <= FoliageField.FindCell(point.Z + radius); row++)
        {
            for (int column = FoliageField.FindCell(point.X - radius); column <= FoliageField.FindCell(point.X + radius); column++)
            {
                _laid.Clear();
                int firstColumn = (int)MathF.Floor(MathF.Max(point.X - radius, column * FoliageCell.Size) / spacing);
                int lastColumn = (int)MathF.Floor(MathF.Min(point.X + radius, (column + 1) * FoliageCell.Size) / spacing);
                int firstRow = (int)MathF.Floor(MathF.Max(point.Z - radius, row * FoliageCell.Size) / spacing);
                int lastRow = (int)MathF.Floor(MathF.Min(point.Z + radius, (row + 1) * FoliageCell.Size) / spacing);
                for (int down = firstRow; down <= lastRow; down++)
                {
                    for (int across = firstColumn; across <= lastColumn; across++)
                    {
                        LatticePlace place = ScatterLattice.At(across, down, spacing, salt);
                        float density = rule.Density * strength * FindShare(point, place.X, place.Z, radius, falloff);
                        if (place.Threshold >= density || FoliageField.FindCell(place.X) != column || FoliageField.FindCell(place.Z) != row || field.Find(place.X, place.Z) >= 0)
                        {
                            continue;
                        }

                        Vector3 position;
                        Vector3 normal;
                        bool onBody;
                        if (!TryFindGround(place.X, place.Z, point.Y, radius, out position, out normal, out onBody))
                        {
                            continue;
                        }

                        if (followsRule)
                        {
                            density *= rule.PassNoise(place.X, place.Z, salt) * _table.Probe.Pass(in rule, layer, position, normal);
                        }

                        if (place.Threshold >= density || !IsFree(field, in rule, entry, place.X, place.Z))
                        {
                            continue;
                        }

                        float scale = float.Lerp(scales.X, scales.Y, place.Size);
                        _laid.Add(FieldCopy.Make(place.X, position.Y, place.Z, place.Turn, scale, entry, place.Pick % plant.File.Variants, onBody, false));
                    }
                }

                laid += _laid.Count;
                Add(field, column, row);
            }
        }

        return laid;
    }

    /// <summary>
    /// Takes plants of an entry, or of any for -1, out of a disc: the share of the strength of them, all at 1, an even one; how many went.
    /// What was set by hand goes only with all.
    /// </summary>
    public int Thin(FoliageField field, ReadOnlySpan<PlantRule> palette, int entry, Vector3 point, float radius, float strength, float falloff)
    {
        int taken = 0;
        for (int row = FoliageField.FindCell(point.Z - radius); row <= FoliageField.FindCell(point.Z + radius); row++)
        {
            for (int column = FoliageField.FindCell(point.X - radius); column <= FoliageField.FindCell(point.X + radius); column++)
            {
                ReadOnlySpan<FieldCopy> copies = field.Get(column, row);
                _laid.Clear();
                for (int i = 0; i < copies.Length; i++)
                {
                    FieldCopy copy = copies[i];
                    float x = copy.GetX(column);
                    float z = copy.GetZ(row);
                    float goes = strength * FindShare(point, x, z, radius, falloff);
                    if ((entry >= 0 && copy.Entry != entry) || goes <= 0 || FindRank(in copy, palette, x, z) < 1 - goes)
                    {
                        _laid.Add(copy);
                    }
                }

                if (_laid.Count < copies.Length)
                {
                    taken += copies.Length - _laid.Count;
                    field.Set(column, row, CollectionsMarshal.AsSpan(_laid));
                    _table.MarkPainted(column, row);
                }
            }
        }

        return taken;
    }

    /// <summary>Sets one plant exactly at a place; false where one stands.</summary>
    public bool Place(FoliageField field, int entry, Vector3 position, float turn, float scale, int variant, bool onBody)
    {
        if (field.Find(position.X, position.Z) >= 0)
        {
            return false;
        }

        _laid.Clear();
        _laid.Add(FieldCopy.Make(position.X, position.Y, position.Z, turn, scale, entry, variant, onBody, true));
        Add(field, FoliageField.FindCell(position.X), FoliageField.FindCell(position.Z));
        return true;
    }

    /// <summary>Takes the plant at a place away; false when none stands there.</summary>
    public bool Take(FoliageField field, float x, float z, out FieldCopy taken)
    {
        taken = default;
        int found = field.Find(x, z);
        if (found < 0)
        {
            return false;
        }

        int column = FoliageField.FindCell(x);
        int row = FoliageField.FindCell(z);
        ReadOnlySpan<FieldCopy> copies = field.Get(column, row);
        taken = copies[found];
        _laid.Clear();
        _laid.AddRange(copies.Slice(0, found));
        _laid.AddRange(copies.Slice(found + 1));
        field.Set(column, row, CollectionsMarshal.AsSpan(_laid));
        _table.MarkPainted(column, row);
        return true;
    }

    /// <summary>The ground a plant would stand on at a place near a height, and whether that is a body; false over none, and on another plant's trunk.</summary>
    public bool TryFindGround(float x, float z, float near, float reach, out Vector3 position, out Vector3 normal, out bool onBody)
    {
        Entity body;
        float far = MathF.Max(reach * 1.5f, LeastReach);
        bool found = _table.Probe.TryFindAny(x, z, near + far, near - far, out position, out normal, out body);
        onBody = !body.IsNone;
        return found && (!onBody || !_table.IsTrunks(body));
    }

    // Among the copies in hand and those there were.
    private bool IsFree(FoliageField field, in PlantRule rule, int entry, float x, float z)
    {
        if (rule.KeepsClear <= 0)
        {
            return true;
        }

        float clear = rule.KeepsClear;
        for (int row = FoliageField.FindCell(z - clear); row <= FoliageField.FindCell(z + clear); row++)
        {
            for (int column = FoliageField.FindCell(x - clear); column <= FoliageField.FindCell(x + clear); column++)
            {
                if (!IsFree(field.Get(column, row), column, row, clear, entry, x, z))
                {
                    return false;
                }
            }
        }

        return IsFree(CollectionsMarshal.AsSpan(_laid), FoliageField.FindCell(x), FoliageField.FindCell(z), clear, entry, x, z);
    }

    private static bool IsFree(ReadOnlySpan<FieldCopy> copies, int column, int row, float clear, int entry, float x, float z)
    {
        for (int i = 0; i < copies.Length; i++)
        {
            float across = copies[i].GetX(column) - x;
            float down = copies[i].GetZ(row) - z;
            if (copies[i].Entry == entry && across * across + down * down < clear * clear)
            {
                return false;
            }
        }

        return true;
    }

    private void Add(FoliageField field, int column, int row)
    {
        if (_laid.Count == 0)
        {
            return;
        }

        _laid.AddRange(field.Get(column, row));
        field.Set(column, row, CollectionsMarshal.AsSpan(_laid));
        _table.MarkPainted(column, row);
    }

    // From 0 for the last to go to 1, whatever density its entry is laid at.
    private float FindRank(in FieldCopy copy, ReadOnlySpan<PlantRule> palette, float x, float z)
    {
        if (copy.IsByHand || copy.Entry >= palette.Length)
        {
            return 0;
        }

        ref readonly PlantRule rule = ref palette[copy.Entry];
        float threshold = ScatterLattice.FindThreshold(x, z, FindSpacing(in rule), ScatterLattice.SaltOf(rule.Plant, 0));
        return threshold / MathF.Max(rule.Density, 0.001f);
    }

    // 1 in the brush's hard middle, falling smoothly to 0 at its rim.
    private static float FindShare(Vector3 point, float x, float z, float radius, float falloff)
    {
        float across = x - point.X;
        float down = z - point.Z;
        float away = MathF.Sqrt(across * across + down * down) / radius;
        if (away >= 1)
        {
            return 0;
        }

        float share = Math.Clamp((1 - away) / MathF.Max(falloff, 0.001f), 0, 1);
        return share * share * (3 - 2 * share);
    }
}
