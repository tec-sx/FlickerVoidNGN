using System;
using System.Numerics;
using Straylight.Engine.Managers.Graphics.Scene;
using Straylight.Framework.Entities;
using Straylight.Framework.Presentation.Graphics.Views;

namespace Straylight.Framework.Presentation.Graphics.Volumes;

/// <summary>
/// The indoor volumes, unturned boxes around their entities. One at a time is the cutaway, the storey opened to the camera.
/// </summary>
public sealed class IndoorTable : VolumeTable
{
    private IndoorDescription[] _indoor;
    private Entity _cutaway;

    internal IndoorTable(TransformManager transforms, EntityManager entities, LayerScenes scenes)
        : base(transforms, entities, scenes)
    {
        _indoor = new IndoorDescription[Capacity];
    }

    /// <summary>The indoor volume opened to the camera, or none.</summary>
    public Entity Cutaway
    {
        get
        {
            return _cutaway;
        }
    }

    public void Add(Entity entity, in IndoorDescription indoor)
    {
        int row = Begin(entity);
        _indoor[row] = indoor;
        AddSceneRow(row);
    }

    public IndoorDescription Get(Entity entity)
    {
        return _indoor[RowOf(entity)];
    }

    public override bool Remove(Entity entity)
    {
        if (entity == _cutaway)
        {
            _cutaway = Entity.None;
        }

        return base.Remove(entity);
    }

    /// <summary>The storey opened to the camera, an entity with an indoor volume; <see cref="Entity.None"/> closes it.</summary>
    public void SetCutaway(Entity indoor)
    {
        if (!indoor.IsNone && !Has(indoor))
        {
            throw new ArgumentException("The cutaway is an indoor volume.", nameof(indoor));
        }

        _cutaway = indoor;
    }

    /// <summary>Every layer's cutaway: the row of the volume opened to the camera in its layer's scene, -1 in the others.</summary>
    internal void WriteCutaway()
    {
        int cutawayLayer = -1;
        if (!_cutaway.IsNone)
        {
            cutawayLayer = GetLayer(_cutaway);
        }

        for (int layer = 0; layer < RenderLayers.Count; layer++)
        {
            RenderScene? scene = Scenes.Find(layer);
            if (scene is null)
            {
                continue;
            }

            scene.Cutaway = -1;
            if (layer == cutawayLayer)
            {
                scene.Cutaway = GetRow(_cutaway);
            }
        }
    }

    private protected override int AddTo(RenderScene scene, Entity entity, int row)
    {
        ref readonly IndoorDescription indoor = ref _indoor[row];
        return scene.Indoors.Add(Vector3.Zero, Vector3.Zero, indoor.Ambient, indoor.OutsideMuted);
    }

    private protected override void Write(int row, Entity entity, RenderScene scene, int sceneRow)
    {
        Vector3 position = Transforms.GetWorldPosition(entity);
        Vector3 half = _indoor[row].Size / 2;
        scene.Indoors.Min[sceneRow] = position - half;
        scene.Indoors.Max[sceneRow] = position + half;
    }

    private protected override int RemoveFrom(RenderScene scene, int sceneRow)
    {
        IndoorVolumes indoors = scene.Indoors;
        int last = indoors.Count - 1;
        indoors.Min[sceneRow] = indoors.Min[last];
        indoors.Max[sceneRow] = indoors.Max[last];
        indoors.Ambient[sceneRow] = indoors.Ambient[last];
        indoors.OutsideMuted[sceneRow] = indoors.OutsideMuted[last];
        indoors.Count = last;
        return last;
    }

    private protected override void MoveRow(int from, int to)
    {
        _indoor[to] = _indoor[from];
    }

    private protected override void Grow(int capacity)
    {
        Array.Resize(ref _indoor, capacity);
    }
}
