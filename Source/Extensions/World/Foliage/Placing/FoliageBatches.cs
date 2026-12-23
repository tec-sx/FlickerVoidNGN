using System;
using Straylight.Engine.Graphics.Scene;
using Straylight.Extensions.Foliage.Plants;
using Straylight.Framework.Graphics;
using Straylight.Framework.Graphics.Batches;
using Straylight.Framework.Graphics.Views;

namespace Straylight.Extensions.Foliage.Placing;

/// <summary>Draws the cells' plants: each cell's as a few batches of copies, tall plants a cell at a time and low ones in squares of 16 metres, which leave the view and thin out by themselves.</summary>
internal sealed class FoliageBatches
{
    /// <summary>The scales a batch's copies lie between.</summary>
    public const float LeastScale = 0.25f;
    public const float MostScale = 4;

    /// <summary>Plants at least so high are drawn a cell at a time.</summary>
    public const float TallFrom = 2;

    // A batch's key is the plant's number, the individual in three bits, the square in four, and whether they are stumps.
    private const int VariantShift = 5;
    private const int VariantMask = 7;

    // The season is followed in so many steps, so a slow autumn seldom touches a batch.
    private const float FallSteps = 16;

    private readonly InstanceBatchTable? _table;
    private ulong[] _keys = new ulong[64];
    private int[] _order = new int[64];
    private Instance[] _copies = new Instance[64];
    private float _leafFall;

    /// <summary>Without graphics nothing is drawn.</summary>
    public FoliageBatches(RenderManager? graphics)
    {
        if (graphics is not null)
        {
            _table = graphics.Batches;
        }
    }

    /// <summary>One batch for each plant, individual and square, its copies in the order they are thinned from; those there are stay and are filled anew.</summary>
    public void Write(FoliageCell cell)
    {
        if (_table is null)
        {
            return;
        }

        int count = SortPlants(cell);
        InstanceBatchTable batches = _table;
        ulong[] oldKeys = cell.BatchKeys;
        BatchHandle[] oldBatches = cell.Batches;
        int old = 0;
        int runs = CountRuns(count);
        ulong[] keys = new ulong[runs];
        BatchHandle[] handles = new BatchHandle[runs];
        Plant?[] plants = new Plant?[runs];
        int start = 0;
        for (int run = 0; run < runs; run++)
        {
            ulong key = _keys[start] >> 32;
            int end = start;
            while (end < count && _keys[end] >> 32 == key)
            {
                ref StandingPlant plant = ref cell.Plants[_order[end]];
                float size = (plant.Scale - LeastScale) / (MostScale - LeastScale);
                uint chance = ScatterLattice.Hash((uint)plant.Id.Value ^ (uint)(plant.Id.Value >> 32));
                _copies[end - start] = new Instance(plant.Position, plant.Turn, size, (byte)chance, (byte)(chance >> 8));
                end++;
            }

            while (old < cell.BatchCount && oldKeys[old] < key)
            {
                batches.Remove(oldBatches[old]);
                old++;
            }

            ReadOnlySpan<Instance> copies = new ReadOnlySpan<Instance>(_copies, 0, end - start);
            ref StandingPlant first = ref cell.Plants[_order[start]];
            keys[run] = key;
            if (first.State != PlantStateType.Felled)
            {
                plants[run] = first.Plant;
            }

            if (old < cell.BatchCount && oldKeys[old] == key)
            {
                handles[run] = oldBatches[old];
                batches.Update(handles[run], copies);
                old++;
            }
            else
            {
                handles[run] = AddBatch(first.Plant, first.Variant, first.State == PlantStateType.Felled, copies);
            }

            start = end;
        }

        while (old < cell.BatchCount)
        {
            batches.Remove(oldBatches[old]);
            old++;
        }

        cell.BatchKeys = keys;
        cell.Batches = handles;
        cell.BatchPlants = plants;
        cell.BatchCount = runs;
    }

    /// <summary>What throws the shadows of the batches written from now on; true when it is not what those there have, and each cell is to be shaded.</summary>
    public bool SetLeafFall(float leafFall)
    {
        leafFall = MathF.Round(leafFall * FallSteps) / FallSteps;
        if (_table is null || leafFall == _leafFall)
        {
            return false;
        }

        _leafFall = leafFall;
        return true;
    }

    /// <summary>Gives the cell's batches the shadows of the season.</summary>
    public void Shade(FoliageCell cell)
    {
        for (int i = 0; i < cell.BatchCount; i++)
        {
            Plant? plant = cell.BatchPlants[i];
            if (plant is null || plant.Falls <= 0)
            {
                continue;
            }

            int variant = (int)(cell.BatchKeys[i] >> VariantShift) & VariantMask;
            _table!.SetShadow(cell.Batches[i], plant.File.CastsShadows, plant.GetShadow(variant, _leafFall));
        }
    }

    private int SortPlants(FoliageCell cell)
    {
        if (_keys.Length < cell.Count)
        {
            _keys = new ulong[cell.Plants.Length];
            _order = new int[cell.Plants.Length];
            _copies = new Instance[cell.Plants.Length];
        }

        int count = 0;
        for (int i = 0; i < cell.Count; i++)
        {
            ref StandingPlant plant = ref cell.Plants[i];
            bool felled = plant.State == PlantStateType.Felled;
            if (plant.State == PlantStateType.Cleared || (felled && plant.Plant.Stumps[plant.Variant] is null))
            {
                continue;
            }

            ulong square = 0;
            if (plant.Plant.File.Height < TallFrom)
            {
                float side = FoliageCell.Size / FoliageCell.Quarters;
                int column = Math.Clamp((int)((plant.Position.X - cell.Column * FoliageCell.Size) / side), 0, FoliageCell.Quarters - 1);
                int row = Math.Clamp((int)((plant.Position.Z - cell.Row * FoliageCell.Size) / side), 0, FoliageCell.Quarters - 1);
                square = (ulong)(row * FoliageCell.Quarters + column);
            }

            ulong key = (ulong)plant.Plant.Number << 8 | (ulong)plant.Variant << VariantShift | square << 1;
            if (felled)
            {
                key |= 1;
            }

            uint rank = (uint)(Math.Clamp(plant.Rank, 0, 1) * 4000000000f);
            _keys[count] = key << 32 | rank;
            _order[count] = i;
            count++;
        }

        Array.Sort(_keys, _order, 0, count);
        return count;
    }

    private int CountRuns(int count)
    {
        int runs = 0;
        for (int i = 0; i < count; i++)
        {
            if (i == 0 || _keys[i] >> 32 != _keys[i - 1] >> 32)
            {
                runs++;
            }
        }

        return runs;
    }

    private BatchHandle AddBatch(Plant plant, int variant, bool felled, ReadOnlySpan<Instance> copies)
    {
        InstanceBatchTable batches = _table!;
        if (felled)
        {
            return batches.Add(plant.Stumps[variant]!, plant.StumpMaterials, copies, LeastScale, MostScale, RenderLayers.World);
        }

        return AddBatch(batches, plant, variant, copies, _leafFall, RenderLayers.World);
    }

    /// <summary>A batch of standing plants on a layer.</summary>
    internal static BatchHandle AddBatch(InstanceBatchTable batches, Plant plant, int variant, ReadOnlySpan<Instance> copies, float leafFall, int layer)
    {
        BatchHandle batch = batches.Add(plant.Meshes[variant], plant.Materials[variant], copies, LeastScale, MostScale, layer);
        batches.SetSway(batch, in plant.Sway);
        batches.SetShadow(batch, plant.File.CastsShadows, plant.GetShadow(variant, leafFall));
        batches.SetDetail(batch, plant.File.Detail, plant.File.IsTuft);
        return batch;
    }
}
