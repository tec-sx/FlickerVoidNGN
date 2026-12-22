using System;
using System.Numerics;
using Straylight.Engine.Managers.Graphics.Scene;
using Straylight.Framework.Entities;
using Straylight.Framework.Presentation.Graphics.Views;

namespace Straylight.Framework.Presentation.Graphics.Volumes;

/// <summary>The volumes of baked or live light, unturned boxes around their entities, each filled with a grid of probes.</summary>
public sealed class ProbeTable : VolumeTable
{
    private ProbeDescription[] _probes;

    internal ProbeTable(TransformManager transforms, EntityManager entities, LayerScenes scenes)
        : base(transforms, entities, scenes)
    {
        _probes = new ProbeDescription[Capacity];
    }

    public void Add(Entity entity, in ProbeDescription probes)
    {
        int row = Begin(entity);
        _probes[row] = probes;
        AddSceneRow(row);
    }

    public ProbeDescription Get(Entity entity)
    {
        return _probes[RowOf(entity)];
    }

    private protected override int AddTo(RenderScene scene, Entity entity, int row)
    {
        ref readonly ProbeDescription probes = ref _probes[row];
        int sceneRow = scene.ProbeVolumes.Add((int)entity.Value, Vector3.Zero, probes.Size, probes.CountX, probes.CountY, probes.CountZ);
        scene.ProbeVolumes.Baked[sceneRow] = probes.Baked;
        return sceneRow;
    }

    private protected override void Write(int row, Entity entity, RenderScene scene, int sceneRow)
    {
        scene.ProbeVolumes.Center[sceneRow] = Transforms.GetWorldPosition(entity);
    }

    private protected override int RemoveFrom(RenderScene scene, int sceneRow)
    {
        ProbeVolumes probes = scene.ProbeVolumes;
        int last = probes.Count - 1;
        probes.Id[sceneRow] = probes.Id[last];
        probes.Center[sceneRow] = probes.Center[last];
        probes.Size[sceneRow] = probes.Size[last];
        probes.CountX[sceneRow] = probes.CountX[last];
        probes.CountY[sceneRow] = probes.CountY[last];
        probes.CountZ[sceneRow] = probes.CountZ[last];
        probes.Baked[sceneRow] = probes.Baked[last];
        probes.Baked[last] = null;
        probes.Count = last;
        return last;
    }

    private protected override void MoveRow(int from, int to)
    {
        _probes[to] = _probes[from];
        _probes[from].Baked = null;
    }

    private protected override void Grow(int capacity)
    {
        Array.Resize(ref _probes, capacity);
    }
}
