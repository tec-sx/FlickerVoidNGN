using System;
using System.Numerics;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Scene;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Views;

namespace Straylight.Framework.Graphics.Batches;

/// <summary>
/// Many copies of one mesh drawn as one row: grass, scattered plants, a crowd's props. A batch is a slot reached by a
/// <see cref="BatchHandle"/>, whose generation catches a handle kept past its batch, holding its copies in an array of its own that
/// its layer's render scene names; changing them moves the row's version on, so the renderer sends them again. A batch may stand on
/// an entity, its copies in the entity's space and placed again in the world when the entity moves or turns; an inactive entity's
/// batch leaves the scene until it is active again. Pattern: data-oriented table.
/// </summary>
public sealed class InstanceBatchTable
{
    private const int MostWaste = 256;

    private readonly TransformManager _transforms;
    private readonly EntityManager _entities;
    private readonly LayerScenes _scenes;
    private readonly MaterialHandle _default;
    private readonly RowOwners _owners = new RowOwners();
    private readonly EntityMap _placed = new EntityMap(16);
    private readonly int[] _waste = new int[RenderLayers.Count];
    private MaterialHandle[] _handles = new MaterialHandle[16];
    private MaterialHandle[] _spare = Array.Empty<MaterialHandle>();
    private int[] _slotOfPlaced;
    private ushort[] _generation = new ushort[16];
    private bool[] _used = new bool[16];

    // The free slots in the order they were given back, each naming the next, so one is used again as late as can be.
    private int[] _nextFree = new int[16];
    private int _firstFree;
    private int _lastFree;
    private int _slots = 1;
    private int _count;
    private Mesh?[] _mesh = new Mesh?[16];
    private Material?[][] _materials = new Material?[16][];
    private Instance[][] _copies = new Instance[16][];
    private Instance[]?[] _local = new Instance[]?[16];
    private int[] _copyCount = new int[16];
    private uint[] _version = new uint[16];
    private float[] _minScale = new float[16];
    private float[] _maxScale = new float[16];
    private SwayProfile[] _sway = new SwayProfile[16];
    private bool[] _casts = new bool[16];
    private Mesh?[] _shadow = new Mesh?[16];
    private float[] _detail = new float[16];
    private bool[] _thins = new bool[16];
    private byte[] _layer = new byte[16];
    private int[] _sceneRow = new int[16];
    private bool[] _inactive = new bool[16];
    private bool[] _hidden = new bool[16];
    private Entity[] _entity = new Entity[16];

    internal InstanceBatchTable(TransformManager transforms, EntityManager entities, LayerScenes scenes, MaterialHandle defaultMaterial)
    {
        _transforms = transforms;
        _entities = entities;
        _scenes = scenes;
        _default = defaultMaterial;
        _slotOfPlaced = new int[_placed.Capacity];
    }

    /// <summary>Batches there are, placed on entities or not.</summary>
    public int Count
    {
        get
        {
            return _count;
        }
    }

    /// <summary>The entities batches stand on.</summary>
    public ReadOnlySpan<Entity> Entities
    {
        get
        {
            return _placed.Entities;
        }
    }

    /// <summary>A batch of copies placed in the world, sized between the two scales: a material a mesh part, the default beyond them.</summary>
    public BatchHandle Add(Mesh mesh, ReadOnlySpan<Material> materials, ReadOnlySpan<Instance> copies, float minScale, float maxScale, int layer)
    {
        LayerScenes.Check(layer);
        int slot = TakeSlot();
        Fill(slot, mesh, materials, copies.Length, minScale, maxScale, layer, Entity.None);
        copies.CopyTo(_copies[slot]);
        AddSceneRow(slot);
        return HandleOf(slot);
    }

    /// <summary>
    /// A batch standing on an entity with a transform, in place of any it had, on the world's layer: its copies stand where the entity
    /// puts them, turned with it about the vertical.
    /// </summary>
    public BatchHandle AddTo(Entity entity, Mesh mesh, ReadOnlySpan<Material> materials, ReadOnlySpan<Instance> copies, float minScale, float maxScale)
    {
        if (!_transforms.Has(entity))
        {
            throw new ArgumentException("A batch's entity has a transform.", nameof(entity));
        }

        Remove(entity);
        int slot = TakeSlot();
        Fill(slot, mesh, materials, copies.Length, minScale, maxScale, RenderLayers.World, entity);
        _local[slot] = copies.ToArray();
        _inactive[slot] = !_entities.IsActive(entity);
        int row = _placed.Add(entity);
        if (row == _slotOfPlaced.Length)
        {
            Array.Resize(ref _slotOfPlaced, _placed.Capacity);
        }

        _slotOfPlaced[row] = slot;
        Place(slot);
        AddSceneRow(slot);
        return HandleOf(slot);
    }

    /// <summary>New copies for the batch, in the world, or in its entity's space for a batch standing on one.</summary>
    public void Update(BatchHandle batch, ReadOnlySpan<Instance> copies)
    {
        int slot = SlotOf(batch);
        _copyCount[slot] = copies.Length;
        Hold(slot, copies.Length);
        if (_entity[slot].IsNone)
        {
            copies.CopyTo(_copies[slot]);
        }
        else
        {
            Instance[]? local = _local[slot];
            if (local is null || local.Length < copies.Length)
            {
                int held = 0;
                if (local is not null)
                {
                    held = local.Length;
                }

                local = new Instance[Math.Max(held * 2, copies.Length)];
                _local[slot] = local;
            }

            copies.CopyTo(local);
            Place(slot);
        }

        Publish(slot);
    }

    public bool Remove(BatchHandle batch)
    {
        if (!IsValid(batch))
        {
            return false;
        }

        int slot = batch.Slot;
        Entity entity = _entity[slot];
        if (!entity.IsNone)
        {
            return Remove(entity);
        }

        Free(slot);
        return true;
    }

    /// <summary>Removes the batch standing on the entity; false for an entity without one.</summary>
    public bool Remove(Entity entity)
    {
        int row = _placed.GetRow(entity);
        if (row < 0)
        {
            return false;
        }

        int slot = _slotOfPlaced[row];
        int moved;
        _placed.Remove(entity, out row, out moved);
        _slotOfPlaced[row] = _slotOfPlaced[moved];
        Free(slot);
        return true;
    }

    public void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = 0; i < destroyed.Length; i++)
        {
            Remove(destroyed[i]);
        }
    }

    public bool IsValid(BatchHandle batch)
    {
        int slot = batch.Slot;
        return !batch.IsNone && slot < _slots && _used[slot] && _generation[slot] == batch.Generation;
    }

    public bool Has(Entity entity)
    {
        return _placed.Has(entity);
    }

    /// <summary>The batch standing on the entity, or none.</summary>
    public BatchHandle Get(Entity entity)
    {
        int row = _placed.GetRow(entity);
        if (row < 0)
        {
            return BatchHandle.None;
        }

        return HandleOf(_slotOfPlaced[row]);
    }

    public Mesh GetMesh(BatchHandle batch)
    {
        return _mesh[SlotOf(batch)]!;
    }

    public ReadOnlySpan<Material?> GetMaterials(BatchHandle batch)
    {
        return _materials[SlotOf(batch)];
    }

    /// <summary>The copies as given: in the world, or in its entity's space.</summary>
    public ReadOnlySpan<Instance> GetCopies(BatchHandle batch)
    {
        int slot = SlotOf(batch);
        Instance[]? local = _local[slot];
        if (local is not null)
        {
            return new ReadOnlySpan<Instance>(local, 0, _copyCount[slot]);
        }

        return new ReadOnlySpan<Instance>(_copies[slot], 0, _copyCount[slot]);
    }

    public float GetMinScale(BatchHandle batch)
    {
        return _minScale[SlotOf(batch)];
    }

    public float GetMaxScale(BatchHandle batch)
    {
        return _maxScale[SlotOf(batch)];
    }

    /// <summary>How the copies move in the wind and give way; only a master that sways reads it.</summary>
    public void SetSway(BatchHandle batch, in SwayProfile sway)
    {
        int slot = SlotOf(batch);
        _sway[slot] = sway;
        WriteDrawing(slot);
    }

    /// <summary>Whether the copies throw shadows, and the mesh that throws them in place of their own; null for their own finest level.</summary>
    public void SetShadow(BatchHandle batch, bool casts, Mesh? shadowMesh)
    {
        int slot = SlotOf(batch);
        _casts[slot] = casts;
        _shadow[slot] = shadowMesh;
        WriteDrawing(slot);
    }

    /// <summary>
    /// How many times its size on screen the copies' level of detail is picked by, and whether fewer of them are drawn as they
    /// shrink, the last ones given leaving first.
    /// </summary>
    public void SetDetail(BatchHandle batch, float scale, bool thins)
    {
        int slot = SlotOf(batch);
        _detail[slot] = scale;
        _thins[slot] = thins;
        WriteDrawing(slot);
    }

    /// <summary>The layer the batch is drawn on; any but the world's is seen only by views of it.</summary>
    public int GetLayer(BatchHandle batch)
    {
        return _layer[SlotOf(batch)];
    }

    public void SetLayer(BatchHandle batch, int layer)
    {
        LayerScenes.Check(layer);
        int slot = SlotOf(batch);
        if (_layer[slot] == layer)
        {
            return;
        }

        RemoveSceneRow(slot);
        _layer[slot] = (byte)layer;
        AddSceneRow(slot);
    }

    public bool IsVisible(BatchHandle batch)
    {
        return !_hidden[SlotOf(batch)];
    }

    /// <summary>A hidden batch keeps its copies and is drawn nowhere until shown.</summary>
    public void SetVisible(BatchHandle batch, bool visible)
    {
        int slot = SlotOf(batch);
        if (_hidden[slot] == !visible)
        {
            return;
        }

        RemoveSceneRow(slot);
        _hidden[slot] = !visible;
        AddSceneRow(slot);
    }

    /// <summary>Its row among its layer's batches, or -1 while it is hidden or its entity inactive.</summary>
    public int GetRow(BatchHandle batch)
    {
        return _sceneRow[SlotOf(batch)];
    }

    internal void SetActive(Entity entity, bool active)
    {
        int row = _placed.GetRow(entity);
        if (row < 0)
        {
            return;
        }

        int slot = _slotOfPlaced[row];
        if (_inactive[slot] == !active)
        {
            return;
        }

        _inactive[slot] = !active;
        if (active)
        {
            AddSceneRow(slot);
        }
        else
        {
            RemoveSceneRow(slot);
        }
    }

    internal int WriteMoved(ReadOnlySpan<Entity> moved)
    {
        if (_placed.Count == 0)
        {
            return 0;
        }

        int written = 0;
        for (int i = 0; i < moved.Length; i++)
        {
            int row = _placed.GetRow(moved[i]);
            if (row < 0 || !_transforms.Has(moved[i]))
            {
                continue;
            }

            int slot = _slotOfPlaced[row];
            Place(slot);
            Publish(slot);
            written++;
        }

        return written;
    }

    /// <summary>Gives back the materials no batch names, in each layer that wastes too many.</summary>
    internal void TrimMaterials()
    {
        for (int layer = 0; layer < RenderLayers.Count; layer++)
        {
            int waste = _waste[layer];
            if (waste < MostWaste)
            {
                continue;
            }

            InstanceBatches rows = _scenes.Find(layer)!.InstanceBatches;
            if (waste * 2 < rows.MaterialTotal)
            {
                continue;
            }

            if (_spare.Length < rows.Materials.Length)
            {
                _spare = new MaterialHandle[rows.Materials.Length];
            }

            int total = 0;
            for (int sceneRow = 0; sceneRow < rows.Count; sceneRow++)
            {
                int count = rows.MaterialCount[sceneRow];
                Array.Copy(rows.Materials, rows.MaterialStart[sceneRow], _spare, total, count);
                rows.MaterialStart[sceneRow] = total;
                total += count;
            }

            MaterialHandle[] used = rows.Materials;
            rows.Materials = _spare;
            _spare = used;
            rows.MaterialTotal = total;
            _waste[layer] = 0;
        }
    }

    private void Fill(int slot, Mesh mesh, ReadOnlySpan<Material> materials, int copies, float minScale, float maxScale, int layer, Entity entity)
    {
        _mesh[slot] = mesh;
        _materials[slot] = materials.ToArray();
        _copies[slot] = new Instance[Math.Max(copies, 1)];
        _local[slot] = null;
        _copyCount[slot] = copies;
        _version[slot] = 1;
        _minScale[slot] = minScale;
        _maxScale[slot] = maxScale;
        _sway[slot] = SwayProfile.Still;
        _casts[slot] = true;
        _shadow[slot] = null;
        _detail[slot] = 1;
        _thins[slot] = false;
        _layer[slot] = (byte)layer;
        _sceneRow[slot] = -1;
        _inactive[slot] = false;
        _hidden[slot] = false;
        _entity[slot] = entity;
    }

    // Room for that many copies; a larger array is named in the batch's row at once.
    private void Hold(int slot, int count)
    {
        if (count <= _copies[slot].Length)
        {
            return;
        }

        _copies[slot] = new Instance[Math.Max(_copies[slot].Length * 2, count)];
        int sceneRow = _sceneRow[slot];
        if (sceneRow >= 0)
        {
            _scenes.Find(_layer[slot])!.InstanceBatches.Copies[sceneRow] = _copies[slot];
        }
    }

    // The local copies placed by the entity's world: moved by it, and turned by its turn about the vertical.
    private void Place(int slot)
    {
        Instance[] local = _local[slot]!;
        ref readonly Matrix4x4 world = ref _transforms.GetWorld(_entity[slot]);
        Vector3 across = Vector3.TransformNormal(Vector3.UnitX, world);
        float yaw = MathF.Atan2(-across.Z, across.X);
        Instance[] placed = _copies[slot];
        int count = _copyCount[slot];
        for (int i = 0; i < count; i++)
        {
            Instance copy = local[i];
            Vector3 position = Vector3.Transform(copy.Position, world);
            placed[i] = new Instance(position, copy.Turn + yaw, copy.Scale, copy.Variant, copy.WindPhase);
        }
    }

    private void Publish(int slot)
    {
        _version[slot]++;
        int sceneRow = _sceneRow[slot];
        if (sceneRow < 0)
        {
            return;
        }

        InstanceBatches rows = _scenes.Find(_layer[slot])!.InstanceBatches;
        rows.Version[sceneRow] = _version[slot];
        rows.CopyCount[sceneRow] = _copyCount[slot];
    }

    private void AddSceneRow(int slot)
    {
        if (_inactive[slot] || _hidden[slot])
        {
            return;
        }

        int layer = _layer[slot];
        InstanceBatches rows = _scenes.Get(layer).InstanceBatches;
        int id = (int)HandleOf(slot).Value;
        int sceneRow = rows.Add(id, _mesh[slot]!.Handle, _copies[slot], _copyCount[slot], _version[slot]);
        rows.MinScale[sceneRow] = _minScale[slot];
        rows.MaxScale[sceneRow] = _maxScale[slot];
        int parts = _mesh[slot]!.PartCount;
        if (_handles.Length < parts)
        {
            _handles = new MaterialHandle[parts * 2];
        }

        Material?[] given = _materials[slot];
        for (int part = 0; part < parts; part++)
        {
            MaterialHandle handle = _default;
            if (part < given.Length && given[part] is not null)
            {
                handle = given[part]!.Handle;
            }

            _handles[part] = handle;
        }

        ReadOnlySpan<MaterialHandle> handles = new ReadOnlySpan<MaterialHandle>(_handles, 0, parts);
        rows.SetMaterials(sceneRow, handles);
        _sceneRow[slot] = sceneRow;
        _owners.Set(layer, sceneRow, slot);
        WriteDrawing(slot);
    }

    // How the batch moves, shades and thins, written to its row in the scene.
    private void WriteDrawing(int slot)
    {
        int sceneRow = _sceneRow[slot];
        if (sceneRow < 0)
        {
            return;
        }

        InstanceBatches rows = _scenes.Find(_layer[slot])!.InstanceBatches;
        MeshHandle shadow = MeshHandle.None;
        if (_shadow[slot] is not null)
        {
            shadow = _shadow[slot]!.Handle;
        }

        rows.Sway[sceneRow] = _sway[slot];
        rows.CastsShadows[sceneRow] = _casts[slot];
        rows.ShadowMesh[sceneRow] = shadow;
        rows.DetailScale[sceneRow] = _detail[slot];
        rows.Thins[sceneRow] = _thins[slot];
    }

    private void RemoveSceneRow(int slot)
    {
        int sceneRow = _sceneRow[slot];
        if (sceneRow < 0)
        {
            return;
        }

        int layer = _layer[slot];
        InstanceBatches rows = _scenes.Find(layer)!.InstanceBatches;
        int last = rows.Count - 1;
        _waste[layer] += rows.MaterialCount[sceneRow];
        if (sceneRow != last)
        {
            rows.Id[sceneRow] = rows.Id[last];
            rows.Mesh[sceneRow] = rows.Mesh[last];
            rows.Copies[sceneRow] = rows.Copies[last];
            rows.CopyCount[sceneRow] = rows.CopyCount[last];
            rows.Version[sceneRow] = rows.Version[last];
            rows.MinScale[sceneRow] = rows.MinScale[last];
            rows.MaxScale[sceneRow] = rows.MaxScale[last];
            rows.StandIn[sceneRow] = rows.StandIn[last];
            rows.StandInDistance[sceneRow] = rows.StandInDistance[last];
            rows.ShadowMesh[sceneRow] = rows.ShadowMesh[last];
            rows.Sway[sceneRow] = rows.Sway[last];
            rows.CastsShadows[sceneRow] = rows.CastsShadows[last];
            rows.DetailScale[sceneRow] = rows.DetailScale[last];
            rows.Thins[sceneRow] = rows.Thins[last];
            rows.MaterialStart[sceneRow] = rows.MaterialStart[last];
            rows.MaterialCount[sceneRow] = rows.MaterialCount[last];
            int owner = _owners.Get(layer, last);
            _owners.Set(layer, sceneRow, owner);
            _sceneRow[owner] = sceneRow;
        }

        rows.Copies[last] = null!;
        rows.Count = last;
        _sceneRow[slot] = -1;
    }

    private int TakeSlot()
    {
        int slot;
        if (_firstFree > 0)
        {
            slot = _firstFree;
            _firstFree = _nextFree[slot];
        }
        else
        {
            slot = _slots;
            if (slot > BatchHandle.MostSlot)
            {
                throw new InvalidOperationException("No more than " + BatchHandle.MostSlot + " batches are drawn at once.");
            }

            _slots++;
            if (slot == _used.Length)
            {
                Grow(_used.Length * 2);
            }

            _generation[slot] = 1;
        }

        _used[slot] = true;
        _count++;
        return slot;
    }

    private void Free(int slot)
    {
        RemoveSceneRow(slot);
        _used[slot] = false;
        _mesh[slot] = null;
        _shadow[slot] = null;
        _materials[slot] = null!;
        _copies[slot] = null!;
        _local[slot] = null;
        _entity[slot] = Entity.None;
        int generation = _generation[slot] + 1;
        if (generation > BatchHandle.MostGeneration)
        {
            generation = 1;
        }

        _generation[slot] = (ushort)generation;
        _nextFree[slot] = 0;
        if (_firstFree == 0)
        {
            _firstFree = slot;
        }
        else
        {
            _nextFree[_lastFree] = slot;
        }

        _lastFree = slot;
        _count--;
    }

    private BatchHandle HandleOf(int slot)
    {
        return new BatchHandle(slot, _generation[slot]);
    }

    private int SlotOf(BatchHandle batch)
    {
        if (!IsValid(batch))
        {
            throw new ArgumentException("The batch was removed, or never was.", nameof(batch));
        }

        return batch.Slot;
    }

    private void Grow(int capacity)
    {
        Array.Resize(ref _generation, capacity);
        Array.Resize(ref _nextFree, capacity);
        Array.Resize(ref _used, capacity);
        Array.Resize(ref _mesh, capacity);
        Array.Resize(ref _materials, capacity);
        Array.Resize(ref _copies, capacity);
        Array.Resize(ref _local, capacity);
        Array.Resize(ref _copyCount, capacity);
        Array.Resize(ref _version, capacity);
        Array.Resize(ref _minScale, capacity);
        Array.Resize(ref _maxScale, capacity);
        Array.Resize(ref _sway, capacity);
        Array.Resize(ref _casts, capacity);
        Array.Resize(ref _shadow, capacity);
        Array.Resize(ref _detail, capacity);
        Array.Resize(ref _thins, capacity);
        Array.Resize(ref _layer, capacity);
        Array.Resize(ref _sceneRow, capacity);
        Array.Resize(ref _inactive, capacity);
        Array.Resize(ref _hidden, capacity);
        Array.Resize(ref _entity, capacity);
    }
}
