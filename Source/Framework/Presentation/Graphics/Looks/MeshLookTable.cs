using System;
using System.Collections.Generic;
using System.Numerics;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Mathematics;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Animation.Animators;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Coats;
using Straylight.Framework.Graphics.Views;

namespace Straylight.Framework.Graphics.Looks;

/// <summary>
/// Which mesh and materials an entity is drawn with, on which layer, with which flags. Each look is a row of its layer's render
/// scene, added as the look is and kept in step after: a frame writes the world and the ball of only the rows that moved, and
/// lends its animator's pose to the skins, never copying it. A removed row's place takes the scene's last row. A hidden look keeps its row and names no
/// mesh. A look may wait for its animator's model, which it takes once the character is made. Pattern: data-oriented table.
/// </summary>
public sealed class MeshLookTable
{
    // Materials no row names, by layer, are given back once there are this many and more than in use.
    private const int MostWaste = 256;

    private readonly EntityMap _map = new EntityMap(256);
    private readonly TransformManager _transforms;
    private readonly EntityManager _entities;
    private readonly LayerScenes _scenes;
    private readonly OutlineRequests _outlines;
    private readonly CoatTable _coats;
    private readonly ResourceManager _resources;
    private readonly MaterialHandle _default;
    private readonly LogCategory _log;
    private readonly RowOwners _owners = new RowOwners();
    private readonly int[] _waste = new int[RenderLayers.Count];
    private MaterialHandle[] _handles = new MaterialHandle[16];
    private MaterialHandle[] _spare = Array.Empty<MaterialHandle>();
    private Mesh?[] _mesh;
    private Material?[][] _materials;
    private MeshFlags[] _flags;
    private byte[] _layer;
    private int[] _sceneRow;
    private bool[] _visible;
    private bool[] _inactive;
    private bool[] _fromAnimator;
    private bool[] _owned;
    private string?[] _animatorModel;
    private bool[] _changed;
    private int[] _movedStamp;
    private int[] _posedStamp;
    private int[] _poseVersion;
    private int[] _poseCount;
    private Entity[] _posed = new Entity[64];
    private int[] _posedPose = new int[64];
    private byte[] _posedLayer = new byte[64];
    private int _posedCount;
    private Entity[] _wasPosed = new Entity[64];
    private int _wasPosedCount;
    private int _coatChanges;

    internal MeshLookTable(TransformManager transforms, EntityManager entities, LayerScenes scenes, OutlineRequests outlines, CoatTable coats, ResourceManager resources, MaterialHandle defaultMaterial, LogCategory log)
    {
        _log = log;
        _transforms = transforms;
        _entities = entities;
        _scenes = scenes;
        _outlines = outlines;
        _coats = coats;
        _resources = resources;
        _default = defaultMaterial;
        int capacity = _map.Capacity;
        _mesh = new Mesh?[capacity];
        _materials = new Material?[capacity][];
        _flags = new MeshFlags[capacity];
        _layer = new byte[capacity];
        _sceneRow = new int[capacity];
        _visible = new bool[capacity];
        _inactive = new bool[capacity];
        _fromAnimator = new bool[capacity];
        _owned = new bool[capacity];
        _animatorModel = new string?[capacity];
        _changed = new bool[capacity];
        _movedStamp = new int[capacity];
        _posedStamp = new int[capacity];
        _poseVersion = new int[capacity];
        _poseCount = new int[capacity];
    }

    public int Count
    {
        get
        {
            return _map.Count;
        }
    }

    public ReadOnlySpan<Entity> Entities
    {
        get
        {
            return _map.Entities;
        }
    }

    /// <summary>
    /// A look on an entity with a transform, in place of any it had, on the world's layer: a material a part, the parts beyond the
    /// materials given drawing with the default material.
    /// </summary>
    public void Add(Entity entity, Mesh mesh, ReadOnlySpan<Material> materials, MeshFlags flags)
    {
        int row = Begin(entity, materials, flags);
        _mesh[row] = mesh;
        AddSceneRow(row);
    }

    /// <summary>
    /// A look another table makes, keeps and writes, such as a solid's: the meshLook kind neither writes nor removes it, and its
    /// owner gives it another mesh when its shape changes.
    /// </summary>
    public void AddOwned(Entity entity, Mesh mesh, ReadOnlySpan<Material> materials, MeshFlags flags)
    {
        int row = Begin(entity, materials, flags);
        _mesh[row] = mesh;
        _owned[row] = true;
        AddSceneRow(row);
    }

    /// <summary>Whether another table made the look with <see cref="AddOwned"/>.</summary>
    public bool IsOwned(Entity entity)
    {
        int row = _map.GetRow(entity);
        return row >= 0 && _owned[row];
    }

    /// <summary>A look drawn with its animator's model, which it takes once its character is made and again if that changes.</summary>
    public void AddForAnimator(Entity entity, ReadOnlySpan<Material> materials, MeshFlags flags)
    {
        int row = Begin(entity, materials, flags);
        _fromAnimator[row] = true;
        AddSceneRow(row);
    }

    public bool Remove(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            return false;
        }

        RemoveSceneRow(row);
        int moved;
        _map.Remove(entity, out row, out moved);
        if (row != moved)
        {
            MoveRow(moved, row);
            _owners.Set(_layer[row], _sceneRow[row], row);
        }

        _mesh[moved] = null;
        _materials[moved] = null!;
        _animatorModel[moved] = null;
        return true;
    }

    public void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = 0; i < destroyed.Length; i++)
        {
            Remove(destroyed[i]);
        }
    }

    public bool Has(Entity entity)
    {
        return _map.Has(entity);
    }

    /// <summary>The mesh it is drawn with; null while it waits for its animator's model.</summary>
    public Mesh? GetMesh(Entity entity)
    {
        return _mesh[RowOf(entity)];
    }

    /// <summary>Draws it with another mesh; a look that took its animator's model keeps this one from now.</summary>
    public void SetMesh(Entity entity, Mesh mesh)
    {
        int row = RowOf(entity);
        _fromAnimator[row] = false;
        SetMeshAt(row, mesh);
    }

    /// <summary>The material given for the part, or null for a part drawn with the default material.</summary>
    public Material? GetMaterial(Entity entity, int part)
    {
        Material?[] materials = _materials[RowOf(entity)];
        if ((uint)part >= (uint)materials.Length)
        {
            return null;
        }

        return materials[part];
    }

    /// <summary>The part's material; one for a part the mesh does not have is kept for a mesh that does.</summary>
    public void SetMaterial(Entity entity, int part, Material material)
    {
        if (part < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(part));
        }

        int row = RowOf(entity);
        Material?[] materials = _materials[row];
        if (part >= materials.Length)
        {
            Array.Resize(ref materials, part + 1);
            _materials[row] = materials;
        }

        materials[part] = material;
        MeshInstances rows = SceneOf(row).Meshes;
        int sceneRow = _sceneRow[row];
        if (part < rows.MaterialCount[sceneRow])
        {
            rows.Materials[rows.MaterialStart[sceneRow] + part] = material.Handle;
            return;
        }

        if (part < PartsOf(row))
        {
            _waste[_layer[row]] += rows.MaterialCount[sceneRow];
            PlaceMaterials(row, rows, sceneRow);
        }
    }

    public MeshFlags GetFlags(Entity entity)
    {
        return _flags[RowOf(entity)];
    }

    public void SetFlags(Entity entity, MeshFlags flags)
    {
        int row = RowOf(entity);
        _flags[row] = flags;
        SceneOf(row).Meshes.Flags[_sceneRow[row]] = flags;
    }

    public bool IsVisible(Entity entity)
    {
        return _visible[RowOf(entity)];
    }

    /// <summary>Hides or shows it; a hidden look keeps its row, which names no mesh. Saves keep what was hidden or shown.</summary>
    public void SetVisible(Entity entity, bool visible)
    {
        int row = RowOf(entity);
        _visible[row] = visible;
        _changed[row] = true;
        SceneOf(row).Meshes.Mesh[_sceneRow[row]] = Shown(row);
    }

    public int GetLayer(Entity entity)
    {
        return _layer[RowOf(entity)];
    }

    /// <summary>Moves the look to another layer's scene, as its last row.</summary>
    public void SetLayer(Entity entity, int layer)
    {
        LayerScenes.Check(layer);
        int row = RowOf(entity);
        if (_layer[row] == layer)
        {
            return;
        }

        RemoveSceneRow(row);
        _layer[row] = (byte)layer;
        AddSceneRow(row);
    }

    /// <summary>The ball around it in the world, as its row was last written.</summary>
    public BoundingSphere GetBounds(Entity entity)
    {
        int row = RowOf(entity);
        MeshInstances rows = SceneOf(row).Meshes;
        int sceneRow = _sceneRow[row];
        Vector3 center = new Vector3(rows.BoundsX[sceneRow], rows.BoundsY[sceneRow], rows.BoundsZ[sceneRow]);
        return new BoundingSphere(center, rows.BoundsRadius[sceneRow]);
    }

    /// <summary>Its row in its layer's scene, or -1 for an entity without a look.</summary>
    public int GetRow(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            return -1;
        }

        return _sceneRow[row];
    }

    /// <summary>The materials as given, a part each, null for a part drawn with the default material.</summary>
    public ReadOnlySpan<Material?> GetMaterials(Entity entity)
    {
        return _materials[RowOf(entity)];
    }

    /// <summary>Whether it was hidden or shown since it was read, so a save keeps it.</summary>
    internal bool WasChanged(Entity entity)
    {
        return _changed[RowOf(entity)];
    }

    /// <summary>What a scene file said is not a change a save keeps.</summary>
    internal void ClearChanged(Entity entity)
    {
        _changed[RowOf(entity)] = false;
    }

    internal bool ComesFromAnimator(Entity entity)
    {
        return _fromAnimator[RowOf(entity)];
    }

    /// <summary>An inactive entity's look names no mesh until it is active again.</summary>
    internal void SetActive(Entity entity, bool active)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            return;
        }

        _inactive[row] = !active;
        SceneOf(row).Meshes.Mesh[_sceneRow[row]] = Shown(row);
    }

    /// <summary>The world and ball of each look whose entity moved; the stamp marks them for the poses written after.</summary>
    internal int WriteMoved(ReadOnlySpan<Entity> moved, int stamp)
    {
        int written = 0;
        ReadOnlySpan<Matrix4x4> worlds = _transforms.Worlds;
        for (int i = 0; i < moved.Length; i++)
        {
            Entity entity = moved[i];
            int row = _map.GetRow(entity);
            if (row < 0)
            {
                continue;
            }

            int place = _transforms.GetRow(entity);
            if (place < 0)
            {
                continue;
            }

            MeshInstances rows = SceneOf(row).Meshes;
            int sceneRow = _sceneRow[row];
            ref readonly Matrix4x4 world = ref worlds[place];
            rows.World[sceneRow] = world;
            WriteBounds(rows, sceneRow, LocalBounds(row), in world);
            rows.Carrier[sceneRow] = (int)_transforms.GetCarrier(entity).Value;
            rows.Coat[sceneRow] = _coats.FindRow(entity, _layer[row]);
            _movedStamp[row] = stamp;
            written++;
        }

        return written;
    }

    /// <summary>The coat each look wears, found again for all of them after any coat came or went.</summary>
    internal void WriteCoats()
    {
        if (_coatChanges == _coats.Changes)
        {
            return;
        }

        _coatChanges = _coats.Changes;
        ReadOnlySpan<Entity> entities = _map.Entities;
        for (int row = 0; row < entities.Length; row++)
        {
            int layer = _layer[row];
            SceneOf(row).Meshes.Coat[_sceneRow[row]] = _coats.FindRow(entities[row], layer);
        }
    }

    /// <summary>The outline each entity whose requests changed shows now.</summary>
    internal void WriteOutlines()
    {
        List<Entity> changed = _outlines.TakeChanged();
        for (int i = 0; i < changed.Count; i++)
        {
            int row = _map.GetRow(changed[i]);
            if (row >= 0)
            {
                SceneOf(row).Meshes.Outline[_sceneRow[row]] = OutlineOf(changed[i]);
            }
        }

        changed.Clear();
    }

    /// <summary>Gives back the materials no row names, in each layer that wastes too many.</summary>
    internal void TrimMaterials()
    {
        for (int layer = 0; layer < RenderLayers.Count; layer++)
        {
            int waste = _waste[layer];
            if (waste < MostWaste)
            {
                continue;
            }

            MeshInstances rows = _scenes.Find(layer)!.Meshes;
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

    /// <summary>
    /// The frame's poses: every layer's skins begun, then each animated look drawn with a skinned mesh lends its animator's joints to
    /// its layer's skins, which read them where they are, its ball made from its pose's box when either it or the entity moved.
    /// Looks waiting for their animator's model take it here. Returns how many poses changed since the frame before.
    /// </summary>
    internal int WritePoses(AnimatorTable animators, int stamp)
    {
        for (int layer = 0; layer < RenderLayers.Count; layer++)
        {
            RenderScene? scene = _scenes.Find(layer);
            if (scene is not null)
            {
                scene.Skins.Begin();
            }
        }

        SwapPosed();
        int changed = 0;
        ReadOnlySpan<Entity> animated = animators.Entities;
        for (int i = 0; i < animated.Length; i++)
        {
            Entity entity = animated[i];
            int row = _map.GetRow(entity);
            if (row < 0)
            {
                continue;
            }

            if (_fromAnimator[row])
            {
                TakeAnimatorModel(row, animators.GetModel(entity));
            }

            Mesh? mesh = _mesh[row];
            if (mesh is null || mesh.JointCount == 0)
            {
                continue;
            }

            if (Shown(row).IsNone)
            {
                // Told it is off screen, so its looks and jiggles rest while nothing shows it.
                AddPosed(entity, row, -1);
                continue;
            }

            AnimatorSkin skin;
            if (!animators.GetSkin(i, out skin))
            {
                continue;
            }

            if (Pose(row, entity, in skin, stamp))
            {
                changed++;
            }
        }

        ClearUnposed(stamp);
        return changed;
    }

    /// <summary>Tells each animator with a skinned look whether a view saw it this frame, and whether anything drew it, a shadow too.</summary>
    internal void TellSeen(AnimatorTable animators, ReadOnlySpan<bool> drawn)
    {
        for (int i = 0; i < _posedCount; i++)
        {
            int pose = _posedPose[i];
            bool isSeen = false;
            bool isDrawn = false;
            int layer = _posedLayer[i];
            if (pose >= 0 && drawn[layer])
            {
                SkinPalette skins = _scenes.Find(layer)!.Skins;
                isSeen = skins.Seen[pose];
                isDrawn = skins.Drawn[pose];
            }

            animators.SetOnScreen(_posed[i], isSeen);
            animators.SetDrawn(_posed[i], isDrawn);
        }
    }

    private int Begin(Entity entity, ReadOnlySpan<Material> materials, MeshFlags flags)
    {
        if (!_transforms.Has(entity))
        {
            throw new ArgumentException("A look's entity has a transform.", nameof(entity));
        }

        Remove(entity);
        int row = _map.Add(entity);
        if (row == _mesh.Length)
        {
            Grow(_map.Capacity);
        }

        _mesh[row] = null;
        _materials[row] = materials.ToArray();
        _flags[row] = flags;
        _layer[row] = RenderLayers.World;
        _visible[row] = true;
        _inactive[row] = !_entities.IsActive(entity);
        _fromAnimator[row] = false;
        _owned[row] = false;
        _animatorModel[row] = null;
        _changed[row] = false;
        _movedStamp[row] = 0;
        _posedStamp[row] = 0;
        _poseVersion[row] = -1;
        _poseCount[row] = 0;
        return row;
    }

    private void AddSceneRow(int row)
    {
        Entity entity = _map.GetEntity(row);
        int layer = _layer[row];
        MeshInstances rows = _scenes.Get(layer).Meshes;
        ref readonly Matrix4x4 world = ref _transforms.GetWorld(entity);
        BoundingSphere local = LocalBounds(row);
        BoundingSphere bounds = local.Transform(in world);
        int sceneRow = rows.Add((int)entity.Value, in world, Shown(row), in bounds);
        rows.Flags[sceneRow] = _flags[row];
        rows.Outline[sceneRow] = OutlineOf(entity);
        rows.Carrier[sceneRow] = (int)_transforms.GetCarrier(entity).Value;
        rows.Coat[sceneRow] = _coats.FindRow(entity, layer);
        _sceneRow[row] = sceneRow;
        _owners.Set(layer, sceneRow, row);
        _poseVersion[row] = -1;
        PlaceMaterials(row, rows, sceneRow);
    }

    // The last scene row takes the removed one's place, and its owner learns where it went.
    private void RemoveSceneRow(int row)
    {
        int layer = _layer[row];
        MeshInstances rows = _scenes.Find(layer)!.Meshes;
        int sceneRow = _sceneRow[row];
        int last = rows.Count - 1;
        _waste[layer] += rows.MaterialCount[sceneRow];
        if (sceneRow != last)
        {
            rows.Id[sceneRow] = rows.Id[last];
            rows.BoundsX[sceneRow] = rows.BoundsX[last];
            rows.BoundsY[sceneRow] = rows.BoundsY[last];
            rows.BoundsZ[sceneRow] = rows.BoundsZ[last];
            rows.BoundsRadius[sceneRow] = rows.BoundsRadius[last];
            rows.World[sceneRow] = rows.World[last];
            rows.Mesh[sceneRow] = rows.Mesh[last];
            rows.MaterialStart[sceneRow] = rows.MaterialStart[last];
            rows.MaterialCount[sceneRow] = rows.MaterialCount[last];
            rows.Flags[sceneRow] = rows.Flags[last];
            rows.Level[sceneRow] = rows.Level[last];
            rows.Outline[sceneRow] = rows.Outline[last];
            rows.Pose[sceneRow] = rows.Pose[last];
            rows.Method[sceneRow] = rows.Method[last];
            rows.Carrier[sceneRow] = rows.Carrier[last];
            rows.Coat[sceneRow] = rows.Coat[last];
            int owner = _owners.Get(layer, last);
            _owners.Set(layer, sceneRow, owner);
            _sceneRow[owner] = sceneRow;
        }

        rows.Count = last;
        _sceneRow[row] = -1;
    }

    private void MoveRow(int from, int to)
    {
        _mesh[to] = _mesh[from];
        _materials[to] = _materials[from];
        _flags[to] = _flags[from];
        _layer[to] = _layer[from];
        _sceneRow[to] = _sceneRow[from];
        _visible[to] = _visible[from];
        _inactive[to] = _inactive[from];
        _fromAnimator[to] = _fromAnimator[from];
        _owned[to] = _owned[from];
        _animatorModel[to] = _animatorModel[from];
        _changed[to] = _changed[from];
        _movedStamp[to] = _movedStamp[from];
        _posedStamp[to] = _posedStamp[from];
        _poseVersion[to] = _poseVersion[from];
        _poseCount[to] = _poseCount[from];
    }

    private void SetMeshAt(int row, Mesh mesh)
    {
        _mesh[row] = mesh;
        Entity entity = _map.GetEntity(row);
        MeshInstances rows = SceneOf(row).Meshes;
        int sceneRow = _sceneRow[row];
        rows.Mesh[sceneRow] = Shown(row);
        rows.Pose[sceneRow] = -1;
        _poseVersion[row] = -1;
        ref readonly Matrix4x4 world = ref _transforms.GetWorld(entity);
        WriteBounds(rows, sceneRow, mesh.Sphere, in world);
        if (rows.MaterialCount[sceneRow] != PartsOf(row))
        {
            _waste[_layer[row]] += rows.MaterialCount[sceneRow];
            PlaceMaterials(row, rows, sceneRow);
        }
    }

    private void TakeAnimatorModel(int row, string model)
    {
        if (model.Length == 0 || ReferenceEquals(model, _animatorModel[row]))
        {
            return;
        }

        _animatorModel[row] = model;
        string built = MeshTable.GetBuiltPath(model);
        Mesh? mesh;
        string? problem;
        if (_resources.TryLoad<Mesh>(built, out mesh, out problem))
        {
            SetMeshAt(row, mesh!);
        }
        else if (_log.IsOn(LogLevel.Warning))
        {
            _log.Write(LogLevel.Warning, "A look waits for its animator's model " + built + ", which can't be read: " + problem);
        }
    }

    // A pose for the row in its layer's skins, lent the animator's arrays; true when it changed since the frame before.
    private bool Pose(int row, Entity entity, in AnimatorSkin skin, int stamp)
    {
        RenderScene scene = _scenes.Find(_layer[row])!;
        SkinPalette skins = scene.Skins;
        MeshInstances rows = scene.Meshes;
        int sceneRow = _sceneRow[row];
        bool changed = skin.Version != _poseVersion[row] || skin.JointCount != _poseCount[row];
        float[] morphs = skin.Morphs;
        int pose = skins.Lend(skin.Joints!, skin.JointCount, skin.Scales, changed, morphs.Length);

        // Lending clears a pose's morph weights, so they are copied every frame.
        if (morphs.Length > 0)
        {
            Span<float> weights = skins.GetMorphs(pose);
            morphs.CopyTo(weights);
        }

        rows.Pose[sceneRow] = pose;
        if ((changed || _movedStamp[row] == stamp) && !skin.Bounds.IsEmpty)
        {
            BoundingSphere local = BoundingSphere.FromBounds(in skin.Bounds);
            ref readonly Matrix4x4 world = ref _transforms.GetWorld(entity);
            WriteBounds(rows, sceneRow, local, in world);
        }

        _poseVersion[row] = skin.Version;
        _poseCount[row] = skin.JointCount;
        _posedStamp[row] = stamp;
        AddPosed(entity, row, pose);
        return changed;
    }

    // Rows posed last frame and not this one draw in their bind pose again.
    private void ClearUnposed(int stamp)
    {
        for (int i = 0; i < _wasPosedCount; i++)
        {
            int row = _map.GetRow(_wasPosed[i]);
            if (row < 0 || _posedStamp[row] == stamp)
            {
                continue;
            }

            SceneOf(row).Meshes.Pose[_sceneRow[row]] = -1;
            _poseVersion[row] = -1;
        }
    }

    private void SwapPosed()
    {
        Entity[] was = _wasPosed;
        _wasPosed = _posed;
        _wasPosedCount = _posedCount;
        _posed = was;
        _posedCount = 0;
        if (_posed.Length < _wasPosed.Length)
        {
            _posed = new Entity[_wasPosed.Length];
        }
    }

    private void AddPosed(Entity entity, int row, int pose)
    {
        int index = _posedCount;
        if (index == _posed.Length)
        {
            GrowPosed();
        }

        if (index == _posedPose.Length)
        {
            Array.Resize(ref _posedPose, _posed.Length);
            Array.Resize(ref _posedLayer, _posed.Length);
        }

        _posed[index] = entity;
        _posedPose[index] = pose;
        _posedLayer[index] = _layer[row];
        _posedCount = index + 1;
    }

    private void GrowPosed()
    {
        Array.Resize(ref _posed, _posed.Length * 2);
    }

    // The row's materials as one run at the end of its layer's, a part each: the part's own, else the default.
    private void PlaceMaterials(int row, MeshInstances rows, int sceneRow)
    {
        int parts = PartsOf(row);
        if (_handles.Length < parts)
        {
            _handles = new MaterialHandle[parts * 2];
        }

        Material?[] given = _materials[row];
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
    }

    private int PartsOf(int row)
    {
        Mesh? mesh = _mesh[row];
        if (mesh is null)
        {
            return _materials[row].Length;
        }

        return mesh.PartCount;
    }

    private BoundingSphere LocalBounds(int row)
    {
        Mesh? mesh = _mesh[row];
        if (mesh is null)
        {
            return new BoundingSphere(Vector3.Zero, 0);
        }

        return mesh.Sphere;
    }

    private static void WriteBounds(MeshInstances rows, int sceneRow, BoundingSphere local, in Matrix4x4 world)
    {
        BoundingSphere bounds = local.Transform(in world);
        rows.BoundsX[sceneRow] = bounds.Center.X;
        rows.BoundsY[sceneRow] = bounds.Center.Y;
        rows.BoundsZ[sceneRow] = bounds.Center.Z;
        rows.BoundsRadius[sceneRow] = bounds.Radius;
    }

    private MeshHandle Shown(int row)
    {
        Mesh? mesh = _mesh[row];
        if (mesh is null || !_visible[row] || _inactive[row])
        {
            return MeshHandle.None;
        }

        return mesh.Handle;
    }

    private Vector4 OutlineOf(Entity entity)
    {
        Vector3 color;
        if (_outlines.TryGetColor(entity, out color))
        {
            return new Vector4(color, 1);
        }

        return Vector4.Zero;
    }

    private RenderScene SceneOf(int row)
    {
        return _scenes.Find(_layer[row])!;
    }

    private int RowOf(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            throw new ArgumentException("The entity has no look.", nameof(entity));
        }

        return row;
    }

    private void Grow(int capacity)
    {
        Array.Resize(ref _mesh, capacity);
        Array.Resize(ref _materials, capacity);
        Array.Resize(ref _flags, capacity);
        Array.Resize(ref _layer, capacity);
        Array.Resize(ref _sceneRow, capacity);
        Array.Resize(ref _visible, capacity);
        Array.Resize(ref _inactive, capacity);
        Array.Resize(ref _fromAnimator, capacity);
        Array.Resize(ref _owned, capacity);
        Array.Resize(ref _animatorModel, capacity);
        Array.Resize(ref _changed, capacity);
        Array.Resize(ref _movedStamp, capacity);
        Array.Resize(ref _posedStamp, capacity);
        Array.Resize(ref _poseVersion, capacity);
        Array.Resize(ref _poseCount, capacity);
    }
}
