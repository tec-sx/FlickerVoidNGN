using System;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Views;

namespace Straylight.Framework.Graphics.Coats;

/// <summary>
/// The coats entities wear: paint on their looks and on those of all that hangs under them, but for what moves by itself
/// (<see cref="TransformManager.GetCarrier"/>) and what wears a coat of its own. Paint read from a file follows it when it changes.
/// </summary>
public sealed class CoatTable : RenderRowTable
{
    private readonly ResourceManager _resources;
    private readonly LogCategory _log;
    private readonly MaterialHandle[] _handles = new MaterialHandle[Coat.MostLayers];

    // What a thing wears that nothing was painted on yet.
    private readonly Coat _bare = new Coat();
    private CoatDescription[] _coat;
    private int _changes;

    internal CoatTable(TransformManager transforms, EntityManager entities, LayerScenes scenes, ResourceManager resources, LogCategory log)
        : base(transforms, entities, scenes)
    {
        _resources = resources;
        _log = log;
        _coat = new CoatDescription[Capacity];
        resources.Changed += HandleChanged;
    }

    /// <summary>Another number after a coat came to a layer's scene or left one, so looks find theirs again.</summary>
    internal int Changes
    {
        get
        {
            return _changes;
        }
    }

    /// <summary>A coat on an entity with a transform, in place of the one it had.</summary>
    public void Add(Entity entity, in CoatDescription coat)
    {
        int row = Begin(entity);
        _coat[row] = coat;
        AddSceneRow(row);
    }

    public override bool Remove(Entity entity)
    {
        if (!Has(entity))
        {
            return false;
        }

        CoatDescription coat = Get(entity);
        base.Remove(entity);
        LetGo(in coat);
        return true;
    }

    public CoatDescription Get(Entity entity)
    {
        return _coat[RowOf(entity)];
    }

    /// <summary>The entity whose coat a look on a layer wears: its own, or the nearest above it up to what takes it along; none for none.</summary>
    public Entity Find(Entity entity, int layer)
    {
        int row;
        return Find(entity, layer, out row);
    }

    /// <summary>The row among a layer's coats of the one an entity's look wears (<see cref="Find(Entity, int)"/>); -1 for none.</summary>
    internal int FindRow(Entity entity, int layer)
    {
        int row;
        Find(entity, layer, out row);
        return row;
    }

    private Entity Find(Entity entity, int layer, out int row)
    {
        row = -1;
        if (Count == 0)
        {
            return Entity.None;
        }

        Entity carrier = Transforms.GetCarrier(entity);
        Entity above = entity;
        while (!above.IsNone)
        {
            row = GetRow(above);
            if (row >= 0 && GetLayer(above) == layer)
            {
                return above;
            }

            row = -1;
            if (above == carrier)
            {
                break;
            }

            above = Transforms.GetParent(above);
        }

        return Entity.None;
    }

    /// <summary>Lets go of every coat's copy on the graphics card, before the card's own end.</summary>
    internal void Dispose()
    {
        _resources.Changed -= HandleChanged;
        for (int row = 0; row < Count; row++)
        {
            _coat[row].Coat?.Dispose();
        }
    }

    private protected override int AddTo(RenderScene scene, Entity entity, int row)
    {
        ref readonly CoatDescription coat = ref _coat[row];
        int layers = Math.Min(coat.Layers.Length, _handles.Length);
        for (int layer = 0; layer < layers; layer++)
        {
            Material? material = coat.Layers[layer];
            _handles[layer] = material is null ? MaterialHandle.None : material.Handle;
        }

        _changes++;
        ReadOnlySpan<MaterialHandle> handles = new ReadOnlySpan<MaterialHandle>(_handles, 0, layers);
        return scene.Coats.Add(PaintOf(row), in Transforms.GetWorld(entity), handles);
    }

    private protected override void Write(int row, Entity entity, RenderScene scene, int sceneRow)
    {
        scene.Coats.World[sceneRow] = Transforms.GetWorld(entity);
    }

    private protected override int RemoveFrom(RenderScene scene, int sceneRow)
    {
        int last = scene.Coats.Count - 1;
        scene.Coats.Remove(sceneRow);
        _changes++;
        return last;
    }

    private protected override void MoveRow(int from, int to)
    {
        _coat[to] = _coat[from];
        _coat[from] = default;
    }

    private protected override void Grow(int capacity)
    {
        Array.Resize(ref _coat, capacity);
    }

    // Paint no thing wears any more gives back its copy on the graphics card, and is read again when it is asked for again.
    private void LetGo(in CoatDescription gone)
    {
        if (gone.Coat is null)
        {
            return;
        }

        for (int row = 0; row < Count; row++)
        {
            if (ReferenceEquals(_coat[row].Coat, gone.Coat))
            {
                return;
            }
        }

        if (gone.File.Length > 0)
        {
            _resources.Forget(gone.File, gone.Coat);
        }

        gone.Coat.Dispose();
    }

    // A file painted anew shows on all that wear it; one that can no longer be read leaves them the paint they had.
    private void HandleChanged(string path)
    {
        if (!path.EndsWith(Coat.Extension, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        for (int row = 0; row < Count; row++)
        {
            if (!ResourcePath.Comparer.Equals(_coat[row].File, path))
            {
                continue;
            }

            Coat? coat;
            string? problem;
            if (!_resources.TryLoad<Coat>(path, out coat, out problem))
            {
                if (_log.IsOn(LogLevel.Warning))
                {
                    _log.Write(LogLevel.Warning, path + " can't be read (" + problem + "); what wears it keeps its paint.");
                }

                return;
            }

            CoatDescription before = _coat[row];
            _coat[row].Coat = coat;
            Entity entity = EntityAt(row);
            int sceneRow = GetRow(entity);
            if (sceneRow >= 0)
            {
                Scenes.Find(GetLayer(entity))!.Coats.Coat[sceneRow] = coat!;
            }

            LetGo(in before);
        }
    }

    private Coat PaintOf(int row)
    {
        Coat? coat = _coat[row].Coat;
        if (coat is null)
        {
            return _bare;
        }

        return coat;
    }
}
