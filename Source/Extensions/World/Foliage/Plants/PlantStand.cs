using System;
using System.Numerics;
using Straylight.Engine.Graphics.Scene;
using Straylight.Extensions.Foliage.Placing;
using Straylight.Framework.Graphics;
using Straylight.Framework.Graphics.Batches;

namespace Straylight.Extensions.Foliage.Plants;

/// <summary>One plant alone at the middle of a layer of its own, for an editor's picture of it.</summary>
public sealed class PlantStand : IDisposable
{
    private readonly InstanceBatchTable _batches;
    private readonly int _layer;
    private BatchHandle _batch;
    private bool _stands;

    public PlantStand(RenderManager graphics, int layer)
    {
        _batches = graphics.Batches;
        _layer = layer;
    }

    /// <summary>Stands an individual of the plant there in place of the last, turned by radians, in a season that has dropped so much of the leaves.</summary>
    public void Show(Plant plant, int variant, float turn, float leafFall)
    {
        Dispose();
        float size = (1 - FoliageBatches.LeastScale) / (FoliageBatches.MostScale - FoliageBatches.LeastScale);
        Instance copy = new Instance(Vector3.Zero, turn, size, 128, 128);
        ReadOnlySpan<Instance> copies = new ReadOnlySpan<Instance>(in copy);
        _batch = FoliageBatches.AddBatch(_batches, plant, variant % plant.Meshes.Length, copies, leafFall, _layer);
        _stands = true;
    }

    /// <summary>Takes the plant away.</summary>
    public void Dispose()
    {
        if (_stands)
        {
            _batches.Remove(_batch);
            _stands = false;
        }
    }
}
