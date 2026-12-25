using System;
using System.Numerics;
using Straylight.Engine.Graphics.Scene;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Views;

namespace Straylight.Framework.Graphics.Volumes;

/// <summary>
/// The indoor volumes, boxes around their entities that turn with them about the world's up axis, and what is cut away of the world
/// so that one sees into a building.
/// </summary>
public sealed class IndoorTable : RenderRowTable
{
    private IndoorDescription[] _indoor;

    internal IndoorTable(TransformManager transforms, EntityManager entities, LayerScenes scenes)
        : base(transforms, entities, scenes)
    {
        _indoor = new IndoorDescription[Capacity];
    }

    /// <summary>What is cut away from the view of the world's layer, from the next frame drawn.</summary>
    public Cutaway Cutaway { get; set; }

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

    /// <summary>The room's box as <see cref="Cutaway"/> takes it, and the sine of its turn.</summary>
    public void GetBox(Entity entity, out Vector3 min, out Vector3 max, out float turn)
    {
        Vector3 position = Transforms.GetWorldPosition(entity);
        Quaternion rotation = Transforms.GetWorldRotation(entity);
        FindBox(position, rotation, _indoor[RowOf(entity)].Size / 2, out min, out max, out turn);
    }

    /// <summary>
    /// A box about a place, turned about the world's up axis as the rotation is: its corners with the world turned back, and the sine of
    /// that turn. One turned further than an eighth is told as the same box with its sides exchanged.
    /// </summary>
    public static void FindBox(Vector3 middle, Quaternion rotation, Vector3 half, out Vector3 min, out Vector3 max, out float turn)
    {
        Vector3 way = Vector3.Transform(Vector3.UnitZ, rotation);
        float angle = MathF.Atan2(way.X, way.Z);
        float quarters = MathF.Round(angle / (MathF.PI / 2));
        turn = MathF.Sin(angle - (quarters * MathF.PI / 2));
        if (MathF.Abs(turn) < 1e-5f)
        {
            turn = 0;
        }

        if (((int)quarters & 1) != 0)
        {
            half = new Vector3(half.Z, half.Y, half.X);
        }

        Vector3 within = IndoorVolumes.ToBox(turn, middle);
        min = within - half;
        max = within + half;
    }

    /// <summary>Hands the cutaway to the world's scene, and none to the others.</summary>
    internal void WriteCutaway()
    {
        for (int layer = 0; layer < RenderLayers.Count; layer++)
        {
            RenderScene? scene = Scenes.Find(layer);
            if (scene is null)
            {
                continue;
            }

            scene.Cutaway = new Cutaway();
            if (layer == RenderLayers.World)
            {
                scene.Cutaway = Cutaway;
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
        IndoorVolumes indoors = scene.Indoors;
        GetBox(entity, out indoors.Min[sceneRow], out indoors.Max[sceneRow], out indoors.Turn[sceneRow]);
    }

    private protected override int RemoveFrom(RenderScene scene, int sceneRow)
    {
        IndoorVolumes indoors = scene.Indoors;
        int last = indoors.Count - 1;
        indoors.Min[sceneRow] = indoors.Min[last];
        indoors.Max[sceneRow] = indoors.Max[last];
        indoors.Ambient[sceneRow] = indoors.Ambient[last];
        indoors.OutsideMuted[sceneRow] = indoors.OutsideMuted[last];
        indoors.Turn[sceneRow] = indoors.Turn[last];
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
