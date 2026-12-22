using System;
using System.Numerics;
using Straylight.Engine.Managers.Graphics.Scene;
using Straylight.Framework.Entities;
using Straylight.Framework.Presentation.Graphics.Views;

namespace Straylight.Framework.Presentation.Graphics.Volumes;

/// <summary>The volumes of fog, each turned with its entity.</summary>
public sealed class FogTable : VolumeTable
{
    private FogVolume[] _fog;

    internal FogTable(TransformManager transforms, EntityManager entities, LayerScenes scenes)
        : base(transforms, entities, scenes)
    {
        _fog = new FogVolume[Capacity];
    }

    public void Add(Entity entity, in FogVolume fog)
    {
        int row = Begin(entity);
        _fog[row] = fog;
        AddSceneRow(row);
    }

    public FogVolume Get(Entity entity)
    {
        return _fog[RowOf(entity)];
    }

    private protected override int AddTo(RenderScene scene, Entity entity, int row)
    {
        return scene.FogVolumes.Add(Vector3.Zero, Quaternion.Identity, in _fog[row]);
    }

    private protected override void Write(int row, Entity entity, RenderScene scene, int sceneRow)
    {
        scene.FogVolumes.Position[sceneRow] = Transforms.GetWorldPosition(entity);
        scene.FogVolumes.Rotation[sceneRow] = Transforms.GetWorldRotation(entity);
    }

    private protected override int RemoveFrom(RenderScene scene, int sceneRow)
    {
        FogVolumes fog = scene.FogVolumes;
        int last = fog.Count - 1;
        fog.Position[sceneRow] = fog.Position[last];
        fog.Rotation[sceneRow] = fog.Rotation[last];
        fog.Volume[sceneRow] = fog.Volume[last];
        fog.Count = last;
        return last;
    }

    private protected override void MoveRow(int from, int to)
    {
        _fog[to] = _fog[from];
    }

    private protected override void Grow(int capacity)
    {
        Array.Resize(ref _fog, capacity);
    }
}
