using System;
using System.Numerics;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Scene;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Looks;
using Straylight.Framework.Graphics.Views;

namespace Straylight.Framework.Graphics.Volumes;

/// <summary>
/// The decals entities carry, each turned and scaled with its entity: it lies on what is taken along by the same thing as itself
/// (<see cref="TransformManager.GetCarrier"/>), so one on a car's door goes with the door and is on nothing the car drives over.
/// </summary>
public sealed class DecalTable : RenderRowTable
{
    private readonly MeshLookTable _looks;
    private readonly MaterialHandle _default;
    private DecalDescription[] _decal;
    private int[] _added;
    private bool[] _changed;
    private bool[] _owned;
    private int _nextAdded;

    internal DecalTable(TransformManager transforms, EntityManager entities, LayerScenes scenes, MeshLookTable looks, MaterialHandle defaultMaterial)
        : base(transforms, entities, scenes)
    {
        _looks = looks;
        _default = defaultMaterial;
        _decal = new DecalDescription[Capacity];
        _added = new int[Capacity];
        _changed = new bool[Capacity];
        _owned = new bool[Capacity];
    }

    /// <summary>A decal on an entity with a transform, over those of its order there are, or in place of the one it had.</summary>
    public void Add(Entity entity, in DecalDescription decal)
    {
        Add(entity, in decal, false);
    }

    /// <summary>A decal another table makes and writes, such as a screen's: the decal kind neither writes nor removes it.</summary>
    public void AddOwned(Entity entity, in DecalDescription decal)
    {
        Add(entity, in decal, true);
    }

    /// <summary>Whether another table made the decal with <see cref="AddOwned"/>.</summary>
    public bool IsOwned(Entity entity)
    {
        return Has(entity) && _owned[RowOf(entity)];
    }

    public DecalDescription Get(Entity entity)
    {
        return _decal[RowOf(entity)];
    }

    /// <summary>How much of it there is, from 0 to 1. Saves keep it.</summary>
    public void SetOpacity(Entity entity, float opacity)
    {
        int row = RowOf(entity);
        _decal[row].Opacity = opacity;
        _changed[row] = true;
        int sceneRow = GetRow(entity);
        if (sceneRow >= 0)
        {
            int layer = GetLayer(entity);
            Scenes.Find(layer)!.Decals.Opacity[sceneRow] = opacity;
        }
    }

    /// <summary>Whether its opacity was set since it was read, so a save keeps it.</summary>
    internal bool WasChanged(Entity entity)
    {
        return _changed[RowOf(entity)];
    }

    private protected override int AddTo(RenderScene scene, Entity entity, int row)
    {
        ref readonly DecalDescription decal = ref _decal[row];
        MaterialHandle material = _default;
        if (decal.Material is not null)
        {
            material = decal.Material.Handle;
        }

        DecalInstances rows = scene.Decals;
        int sceneRow = rows.Add(Vector3.Zero, Quaternion.Identity, decal.Size, material);
        rows.Opacity[sceneRow] = decal.Opacity;
        rows.Order[sceneRow] = decal.Order;
        rows.Added[sceneRow] = _added[row];
        rows.Tiling[sceneRow] = decal.Tiling;
        rows.Premultiplied[sceneRow] = decal.IsPremultiplied;
        return sceneRow;
    }

    private protected override void Write(int row, Entity entity, RenderScene scene, int sceneRow)
    {
        ref readonly Matrix4x4 world = ref Transforms.GetWorld(entity);
        float across = new Vector3(world.M11, world.M12, world.M13).Length();
        float up = new Vector3(world.M21, world.M22, world.M23).Length();
        float deep = new Vector3(world.M31, world.M32, world.M33).Length();
        Vector3 size = _decal[row].Size * new Vector3(across, up, deep);
        Quaternion rotation = Transforms.GetWorldRotation(entity);
        scene.Decals.Place(sceneRow, world.Translation, rotation, size);
        Entity carrier = FindCarrier(entity);
        scene.Decals.Carrier[sceneRow] = (int)carrier.Value;
    }

    private protected override int RemoveFrom(RenderScene scene, int sceneRow)
    {
        int last = scene.Decals.Count - 1;
        scene.Decals.Remove(sceneRow);
        return last;
    }

    private protected override void MoveRow(int from, int to)
    {
        _decal[to] = _decal[from];
        _added[to] = _added[from];
        _changed[to] = _changed[from];
        _owned[to] = _owned[from];
        _decal[from].Material = null;
    }

    private protected override void Grow(int capacity)
    {
        Array.Resize(ref _decal, capacity);
        Array.Resize(ref _added, capacity);
        Array.Resize(ref _changed, capacity);
        Array.Resize(ref _owned, capacity);
    }

    private void Add(Entity entity, in DecalDescription decal, bool isOwned)
    {
        int added = _nextAdded;
        if (Has(entity))
        {
            added = _added[RowOf(entity)];
        }
        else
        {
            _nextAdded++;
        }

        int row = Begin(entity);
        _decal[row] = decal;
        _added[row] = added;
        _changed[row] = false;
        _owned[row] = isOwned;
        AddSceneRow(row);
    }

    // What takes the decal along. One that moves by itself, as a sequence moves a painted shadow over a wall, would lie on itself
    // alone: with nothing to see there it lies on what it hangs on.
    private Entity FindCarrier(Entity entity)
    {
        Entity carrier = Transforms.GetCarrier(entity);
        if (carrier != entity || IsSeen(entity))
        {
            return carrier;
        }

        Entity parent = Transforms.GetParent(entity);
        if (parent.IsNone)
        {
            return Entity.None;
        }

        return Transforms.GetCarrier(parent);
    }

    // Whether the entity or any under it has a look.
    private bool IsSeen(Entity entity)
    {
        if (_looks.Has(entity))
        {
            return true;
        }

        for (Entity child = Transforms.GetFirstChild(entity); !child.IsNone; child = Transforms.GetNextSibling(child))
        {
            if (IsSeen(child))
            {
                return true;
            }
        }

        return false;
    }
}
