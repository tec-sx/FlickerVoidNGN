using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Props.Breaking;
using Straylight.Extensions.Props.Contacts;
using Straylight.Extensions.Props.Elements;
using Straylight.Extensions.Props.Files;
using Straylight.Extensions.Props.Holding;
using Straylight.Extensions.Props.Making;
using Straylight.Extensions.Props.Matter;
using Straylight.Extensions.Props.Parts;
using Straylight.Extensions.Props.Seats;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Events;
using Straylight.Framework.Graphics;
using Straylight.Framework.Graphics.Solids;
using Straylight.Framework.Physics;
using Straylight.Framework.Physics.Bodies;
using Straylight.Framework.Physics.Layers;

namespace Straylight.Extensions.Props;

/// <summary>
/// The props of the loaded scenes. One that stands still is a mesh row and a static body of its file's shared mesh and shape; a loose
/// one lies asleep until something touches it; a part that moves is a body of its own on a joint. No loop walks them all: what is
/// awake, moving, burning or held is in short lists.
/// </summary>
public sealed class PropTable
{
    // The numbers that make the ids of a prop's own entities from its own: parts take their numbers in the file.
    private const ulong HelperIds = 4096;
    private const ulong PieceIds = 8192;

    /// <summary>The parts that move.</summary>
    public readonly PropParts Parts;

    /// <summary>The pieces of those that broke.</summary>
    public readonly PropPieces Pieces;

    /// <summary>What is held and by whom.</summary>
    public readonly HoldTable Holds;

    /// <summary>Fire and water.</summary>
    public readonly PropElements Elements;

    /// <summary>Who sits on what.</summary>
    public readonly PropSeats Seats;
    public readonly PropMatterTable Matter;

    internal readonly PropContacts Contacts;
    internal readonly PropLights Lights;
    internal readonly PropMarks Marks;
    internal readonly PropOptions Options;

    private readonly Game _game;
    private readonly PropLibrary _library;
    private readonly SolidMerge _merge = new SolidMerge();
    private readonly EntityMap _map = new EntityMap(64);
    private readonly Dictionary<Entity, Entity> _owners = new Dictionary<Entity, Entity>();
    private readonly Dictionary<PropFile, PropModel> _models = new Dictionary<PropFile, PropModel>();
    private readonly Dictionary<string, Material?> _materials = new Dictionary<string, Material?>(StringComparer.OrdinalIgnoreCase);
    private readonly List<PropEvent> _told = new List<PropEvent>();
    private readonly EventList<PropEvent> _events;
    private PropRow[] _rows;
    private readonly Material[] _painted = new Material[PropFile.MostLooks];
    private int _madeModels;
    private int _version;
    private int _filesVersion;

    internal PropTable(Game game, PropLibrary library, PropMatterTable matter, PropOptions options)
    {
        _game = game;
        _library = library;
        Matter = matter;
        Options = options;
        _rows = new PropRow[_map.Capacity];
        _events = game.Events.Declare<PropEvent>(this);
        Parts = new PropParts(game, this);
        Pieces = new PropPieces(game, this);
        Holds = new HoldTable(game, this);
        Marks = new PropMarks(game);
        Contacts = new PropContacts(game, this);
        Lights = new PropLights(game, this);
        Elements = new PropElements(game, this);
        Seats = new PropSeats(game, this);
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

    /// <summary>Counts the props that came, went or changed what they are, so whoever offers something on each looks again only then.</summary>
    public int Version
    {
        get
        {
            return _version;
        }
    }

    public bool Has(Entity entity)
    {
        return _map.Has(entity);
    }

    /// <summary>The prop an entity is, or is a part, a light or a piece of; none when it is none of them.</summary>
    public Entity FindProp(Entity entity)
    {
        if (_map.Has(entity))
        {
            return entity;
        }

        Entity owner;
        if (_owners.TryGetValue(entity, out owner))
        {
            return owner;
        }

        return Entity.None;
    }

    public PropFile GetFile(Entity prop)
    {
        return Get(prop).Model.File;
    }

    public PropFlags GetFlags(Entity prop)
    {
        return Get(prop).Flags;
    }

    /// <summary>Kilograms, its parts with it.</summary>
    public float GetMass(Entity prop)
    {
        return Get(prop).Model.Mass;
    }

    /// <summary>How much of it is under water when it floats, 0 to 1; 1 for one that sinks.</summary>
    public float GetDraught(Entity prop)
    {
        PropModel model = Get(prop).Model;
        float volume = 0;
        for (int i = 0; i < model.Groups.Length; i++)
        {
            volume += model.Groups[i].Volume;
        }

        return MathF.Min(model.Mass / MathF.Max(PropElements.WaterDensity * volume, 1e-6f), 1);
    }

    public PropMatter GetMatter(Entity prop)
    {
        int row = Get(prop).Model.File.Matter;
        return Matter.Get(row);
    }

    /// <summary>The box round it in its own space, shut.</summary>
    public Bounds GetBounds(Entity prop)
    {
        return Get(prop).Model.Bounds;
    }

    /// <summary>A helper's place in the world, riding its part.</summary>
    public bool TryGetPlace(Entity prop, string helper, out Vector3 position, out Quaternion rotation)
    {
        ref PropRow row = ref Get(prop);
        int found = row.Model.File.FindHelper(helper);
        if (found < 0)
        {
            position = Vector3.Zero;
            rotation = Quaternion.Identity;
            return false;
        }

        GetPlace(prop, found, out position, out rotation);
        return true;
    }

    /// <summary>The place of a helper by its number in the file, in the world, riding its part.</summary>
    public void GetPlace(Entity prop, int helper, out Vector3 position, out Quaternion rotation)
    {
        ref PropRow row = ref Get(prop);
        ref readonly PropHelper at = ref row.Model.File.Helpers[helper];
        Entity carrier;
        Vector3 origin;
        FindCarrier(in row, at.Part, out carrier, out origin);
        Matrix4x4 world = _game.Transforms.GetWorld(carrier);
        position = Vector3.Transform(at.Position - origin, world);
        rotation = Quaternion.Normalize(_game.Transforms.GetWorldRotation(carrier) * at.Rotation);
    }

    /// <summary>Makes a prop of the file on an entity with a place, no body and no look.</summary>
    public void Add(Entity entity, PropFile file, in PropPlacement placement)
    {
        if (_map.Has(entity))
        {
            throw new InvalidOperationException("The entity is a prop already.");
        }

        if (!_game.Transforms.Has(entity) || _game.Physics.HasBody(entity))
        {
            throw new ArgumentException("A prop's entity has a transform and no body of its own.", nameof(entity));
        }

        DestroyDead();
        PropRow made = new PropRow();
        made.Entity = entity;
        made.Model = TakeModel(file);
        made.Placed = placement;
        made.Pieces = Array.Empty<Entity>();
        made.Variant = FindVariant(file, placement.Variant);
        made.Wear = Math.Clamp(placement.Wear, 0, 1);
        PropBodyType body = file.Body;
        if (placement.Body.HasValue)
        {
            body = placement.Body.Value;
        }

        made.Set(PropFlags.Loose, body == PropBodyType.Loose);
        made.Set(PropFlags.On, StartsOn(file, placement.On));
        made.MadePosition = _game.Transforms.GetWorldPosition(entity);
        made.MadeRotation = _game.Transforms.GetWorldRotation(entity);
        int row = _map.Add(entity);
        if (row == _rows.Length)
        {
            Array.Resize(ref _rows, _map.Capacity);
        }

        _rows[row] = made;
        PropMatter matter = Matter.Get(file.Matter);
        _game.EntityTags.Grant(entity, matter.Surface);
        Make(ref _rows[row], null);
        Seats.Follow(entity);
        _version++;
        if (placement.IsBroken && file.Break is not null)
        {
            Pieces.Scatter(ref _rows[row]);
        }
    }

    /// <summary>Takes the prop away, its parts and pieces with it; the entity stays. One that is no prop is skipped.</summary>
    public void Remove(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            return;
        }

        Holds.Forget(entity);
        Elements.Forget(entity);
        Contacts.Forget(entity);
        Seats.Forget(entity);
        Pieces.Clear(ref _rows[row]);
        Unmake(ref _rows[row]);
        PropModel model = _rows[row].Model;
        LeaveModel(model);
        int gap;
        int moved;
        _map.Remove(entity, out gap, out moved);
        _rows[gap] = _rows[moved];
        _rows[moved] = new PropRow();
        _version++;
    }

    public void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = 0; i < destroyed.Length; i++)
        {
            Remove(destroyed[i]);
            Holds.LetGoOf(destroyed[i]);
            Seats.Release(destroyed[i]);
            _owners.Remove(destroyed[i]);
        }

        Marks.RemoveDestroyed();
    }

    /// <summary>Turns a still one loose, or stands a loose one still where it is.</summary>
    public void SetBody(Entity prop, PropBodyType body)
    {
        ref PropRow row = ref Get(prop);
        bool loose = body == PropBodyType.Loose;
        if (row.Has(PropFlags.Loose) == loose)
        {
            return;
        }

        Holds.Forget(prop);
        row.Set(PropFlags.Loose, loose);
        row.IsUsed = true;
        if (!row.Has(PropFlags.Broken))
        {
            PropRig? before = row.Rig;
            Unmake(ref row);
            Make(ref row, before);
        }

        if (loose && _game.Physics.HasBody(prop))
        {
            _game.Physics.Wake(prop);
        }

        _version++;
    }

    /// <summary>Every light of it, what glows with them, and the sounds that play while it is on.</summary>
    public void SetOn(Entity prop, bool on)
    {
        SetOn(prop, on, Entity.None);
    }

    internal void SetOn(Entity prop, bool on, Entity who)
    {
        ref PropRow row = ref Get(prop);
        bool shines = on && !row.Has(PropFlags.Broken) && HasLight(row.Model.File);
        if (row.Has(PropFlags.On) == shines)
        {
            return;
        }

        row.Set(PropFlags.On, shines);
        row.IsUsed = true;
        Lights.Show(in row);
        Paint(in row);
        PropEventType type = PropEventType.SwitchedOff;
        if (shines)
        {
            type = PropEventType.SwitchedOn;
        }

        Tell(type, prop, who, -1, 0);
    }

    /// <summary>Gives a loose one a velocity, as a gust or a kick would; a still one stays.</summary>
    public void Push(Entity prop, Vector3 velocity)
    {
        ref PropRow row = ref Get(prop);
        if (row.Has(PropFlags.Loose) && !row.Has(PropFlags.Seated) && _game.Physics.HasBody(prop))
        {
            _game.Physics.Wake(prop);
            _game.Physics.SetVelocity(prop, velocity);
        }
    }

    public void SetVariant(Entity prop, string variant)
    {
        ref PropRow row = ref Get(prop);
        row.Variant = FindVariant(row.Model.File, variant);
        row.IsUsed = true;
        Paint(in row);
    }

    /// <summary>0 for new to 1; from a half on it shows the worn twins of its looks.</summary>
    public void SetWear(Entity prop, float wear)
    {
        ref PropRow row = ref Get(prop);
        row.Wear = Math.Clamp(wear, 0, 1);
        row.IsUsed = true;
        Paint(in row);
    }

    /// <summary>Breaks it at the point of the world as a knock of the speed would; false for one that does not break or did already.</summary>
    public bool Break(Entity prop, Vector3 point, float speed, Entity by)
    {
        return Pieces.Break(prop, point, speed, by);
    }

    /// <summary>Whole again and shut, where it stood; its pieces go.</summary>
    public void Mend(Entity prop)
    {
        ref PropRow row = ref Get(prop);
        Elements.Forget(prop);
        row.Set(PropFlags.Burnt | PropFlags.Burning | PropFlags.Charred, false);
        row.IsUsed = true;
        if (row.Has(PropFlags.Broken))
        {
            MakeWhole(ref row);
            Tell(PropEventType.Mended, prop, Entity.None, -1, 0);
        }
        else
        {
            Paint(in row);
        }
    }

    /// <summary>A broken one as it was made, with nothing told.</summary>
    internal void MakeWhole(ref PropRow row)
    {
        Pieces.Clear(ref row);
        Unmake(ref row);
        row.Set(PropFlags.Broken, false);
        _game.Transforms.SetWorld(row.Entity, row.MadePosition, row.MadeRotation);
        Make(ref row, null);
        _version++;
    }

    /// <summary>Makes the props of files changed on disk again; one whose file can no longer be read keeps the one it has.</summary>
    internal void FollowFiles()
    {
        if (_filesVersion == _library.Version)
        {
            return;
        }

        _filesVersion = _library.Version;
        for (int i = 0; i < _map.Count; i++)
        {
            ref PropRow row = ref _rows[i];
            PropFile? read = _library.Find(row.Model.File.Path);
            if (read is null || read == row.Model.File)
            {
                continue;
            }

            Holds.Forget(row.Entity);
            Pieces.Clear(ref row);
            Unmake(ref row);
            LeaveModel(row.Model);
            row.Model = TakeModel(read);
            row.Variant = FindVariant(read, row.Placed.Variant);
            row.Set(PropFlags.Broken, false);
            Make(ref row, null);
            Seats.Follow(row.Entity);
        }

        _version++;
    }

    internal ref PropRow Get(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            throw new ArgumentException("The entity is no prop.", nameof(entity));
        }

        return ref _rows[row];
    }

    internal void Tell(PropEventType type, Entity prop, Entity who, int part, float speed)
    {
        PropEvent told = new PropEvent();
        told.Type = type;
        told.Prop = prop;
        told.Who = who;
        told.Part = part;
        told.Point = _game.Transforms.GetWorldPosition(prop);
        told.Speed = speed;
        _told.Add(told);
    }

    /// <summary>Lets go of what all props share, once the last is gone.</summary>
    internal void Clear()
    {
        for (int i = _map.Count - 1; i >= 0; i--)
        {
            Remove(_map.GetEntity(i));
        }

        Marks.Clear();
        Elements.Clear();
    }

    /// <summary>What was told since the last time becomes the game's list.</summary>
    internal void PublishEvents()
    {
        _events.Clear();
        for (int i = 0; i < _told.Count; i++)
        {
            PropEvent told = _told[i];
            _events.Add(in told);
        }

        _told.Clear();
    }

    /// <summary>Makes an entity of the prop's own at a place of its space, under a parent or free in the world.</summary>
    internal Entity MakeOwn(in PropRow row, ulong number, string name, in Transform place, Entity parent)
    {
        Entity made = _game.Entities.Create();
        _game.Transforms.Add(made, in place, parent);
        EntityId id = _game.Names.GetId(row.Entity).Combine(new EntityId(number));
        _game.Names.Set(made, id, name);
        _owners[made] = row.Entity;
        return made;
    }

    internal Entity MakePiece(in PropRow row, int piece, in Transform place)
    {
        return MakeOwn(in row, PieceIds + (ulong)piece, "Piece", in place, Entity.None);
    }

    internal Entity MakeHelper(in PropRow row, int helper)
    {
        ref readonly PropHelper at = ref row.Model.File.Helpers[helper];
        Entity carrier;
        Vector3 origin;
        FindCarrier(in row, at.Part, out carrier, out origin);
        Transform place = Transform.Identity;
        place.Position = at.Position - origin;
        place.Rotation = at.Rotation;
        return MakeOwn(in row, HelperIds + (ulong)helper, at.Name, in place, carrier);
    }

    /// <summary>Its look goes at once, before the mesh the props share may go.</summary>
    internal void DestroyOwn(Entity entity)
    {
        if (entity.IsNone || !_owners.Remove(entity))
        {
            return;
        }

        _game.Physics.RemoveBody(entity);
        if (_game.Graphics is not null)
        {
            _game.Graphics.Meshes.Remove(entity);
            _game.Graphics.Lights.Remove(entity);
        }

        if (_game.Entities.IsAlive(entity))
        {
            _game.Entities.Destroy(entity);
            _game.Names.Remove(entity);
        }
    }

    /// <summary>Draws the group on the entity as the prop looks now.</summary>
    internal void Draw(in PropRow row, ModelGroup group, Entity entity)
    {
        if (_game.Graphics is null || group.Mesh is null)
        {
            return;
        }

        for (int i = 0; i < group.Slots.Length; i++)
        {
            _painted[i] = GetMaterial(in row, group.Slots[i])!;
        }

        ReadOnlySpan<Material> materials = new ReadOnlySpan<Material>(_painted, 0, group.Slots.Length);
        _game.Graphics.Meshes.AddOwned(entity, group.Mesh, materials, MeshFlags.None);
    }

    /// <summary>Gives the group's body to the entity where it stands; one that moves lies asleep.</summary>
    internal void AddBody(ModelGroup group, Entity entity, bool moves, PhysicsLayerType layer, bool isObstacle)
    {
        if (group.Shape.IsNone)
        {
            return;
        }

        BodyKindType kind = BodyKindType.Static;
        if (moves)
        {
            kind = BodyKindType.Dynamic;
        }

        PropMatter matter = Matter.Get(group.Matter);
        BodyDescription body = BodyDescription.Of(kind, group.Shape);
        body.Layer = layer;
        body.Friction = matter.Friction;
        body.Restitution = matter.Bounce;
        body.IsObstacle = isObstacle;
        body.IsOwned = true;
        body.AngularDamping = 0.15f;
        if (moves)
        {
            body.Mass = group.Mass;
            body.CenterOfMass = group.CenterOffset;
            body.StartsAsleep = true;
        }

        _game.Physics.AddBody(entity, in body);
    }

    /// <summary>Its materials again, after something changed how it looks; no mesh is made.</summary>
    internal void Paint(in PropRow row)
    {
        if (_game.Graphics is null)
        {
            return;
        }

        PropModel model = row.Model;
        for (int i = 1; i < model.Groups.Length && row.Rig is not null; i++)
        {
            Paint(in row, model.Groups[i], row.Rig.Parts[i - 1]);
        }

        if (!row.Has(PropFlags.Broken))
        {
            Paint(in row, model.Groups[0], row.Entity);
            return;
        }

        if (model.LeavesRest)
        {
            Paint(in row, model.GetRest(), row.Entity);
        }

        ModelGroup[] pieces = model.GetPieces();
        for (int i = 0; i < row.Pieces.Length; i++)
        {
            Paint(in row, pieces[i], row.Pieces[i]);
        }
    }

    /// <summary>What a material's file holds, told once when it can't be read.</summary>
    internal Material? FindMaterial(string path)
    {
        if (path.Length == 0 || _game.Graphics is null)
        {
            return null;
        }

        Material? material;
        if (_materials.TryGetValue(path, out material))
        {
            return material;
        }

        string? problem;
        if (!_game.Engine.Resources.TryLoad<Material>(path, out material, out problem))
        {
            _library.Warn("The material " + path + " of a prop can't be read (" + problem + "), so it draws with the default.");
            material = null;
        }

        _materials.Add(path, material);
        return material;
    }

    /// <summary>The still or loose prop itself as it stands once it broke: what is left of it, or nothing.</summary>
    internal void MakeRest(ref PropRow row, PropRig? before)
    {
        if (!row.Model.LeavesRest)
        {
            return;
        }

        ModelGroup rest = row.Model.GetRest();
        Draw(in row, rest, row.Entity);
        AddRootBody(in row, rest);
        if (row.Model.Groups.Length > 1)
        {
            row.Rig = new PropRig();
            Parts.Make(in row, row.Rig, before);
        }
    }

    /// <summary>Tells those who watch <see cref="Version"/>.</summary>
    internal void Change()
    {
        _version++;
    }

    /// <summary>Metres a second it moves; nothing for one with no body that moves.</summary>
    internal Vector3 GetVelocity(Entity entity)
    {
        PhysicsManager physics = _game.Physics;
        if (!physics.HasBody(entity) || physics.GetKind(entity) == BodyKindType.Static)
        {
            return Vector3.Zero;
        }

        return physics.GetVelocity(entity);
    }

    /// <summary>Takes its look, its body, its parts and its lights away.</summary>
    internal void Unmake(ref PropRow row)
    {
        Entity entity = row.Entity;
        Lights.Forget(entity);
        Parts.Forget(entity);
        if (row.Rig is not null)
        {
            for (int i = 0; i < row.Rig.Helpers.Length; i++)
            {
                DestroyOwn(row.Rig.Helpers[i]);
            }

            for (int i = row.Rig.Parts.Length - 1; i >= 0; i--)
            {
                DestroyOwn(row.Rig.Parts[i]);
            }

            row.Rig = null;
        }

        _game.Physics.RemoveBody(entity);
        if (_game.Graphics is not null)
        {
            _game.Graphics.Meshes.Remove(entity);
        }
    }

    /// <summary>A loose one stands firm while it is sat on, and is loose again after; one with parts on joints keeps its body.</summary>
    internal void SetFirm(Entity prop, bool isTaken)
    {
        ref PropRow row = ref Get(prop);
        if (row.Has(PropFlags.Seated) == isTaken)
        {
            return;
        }

        row.Set(PropFlags.Seated, isTaken);
        if (row.Has(PropFlags.Loose) && !row.Has(PropFlags.Broken) && row.Model.Groups.Length == 1)
        {
            _game.Physics.RemoveBody(prop);
            AddRootBody(in row, row.Model.Groups[0]);
        }
    }

    private void AddRootBody(in PropRow row, ModelGroup group)
    {
        bool isFirm = row.Has(PropFlags.Seated) && row.Model.Groups.Length == 1;
        bool loose = row.Has(PropFlags.Loose) && !isFirm;
        PhysicsLayerType layer = PhysicsLayerType.Static;
        if (loose)
        {
            layer = PhysicsLayerType.Loose;
        }

        AddBody(group, row.Entity, loose, layer, !loose && row.Model.File.IsObstacle);
    }

    // The parts of one made again stand as open as they did.
    private void Make(ref PropRow row, PropRig? before)
    {
        ModelGroup[] groups = row.Model.Groups;
        Draw(in row, groups[0], row.Entity);
        AddRootBody(in row, groups[0]);
        if (groups.Length > 1 || row.Model.File.Helpers.Length > 0)
        {
            row.Rig = new PropRig();
            Parts.Make(in row, row.Rig, before);
            Lights.Make(in row, row.Rig);
        }
    }

    // The entity that carries a part and where its space stands in the prop's.
    private static void FindCarrier(in PropRow row, int part, out Entity carrier, out Vector3 origin)
    {
        carrier = row.Entity;
        origin = Vector3.Zero;
        if (part < 0 || row.Rig is null)
        {
            return;
        }

        int group = row.Model.FindGroup(part);
        if (group > 0 && !row.Rig.Parts[group - 1].IsNone)
        {
            carrier = row.Rig.Parts[group - 1];
            origin = row.Model.Groups[group].Origin;
        }
    }

    private void Paint(in PropRow row, ModelGroup group, Entity entity)
    {
        bool isDrawn = !entity.IsNone && _game.Graphics!.Meshes.Has(entity);
        for (int i = 0; i < group.Slots.Length && isDrawn; i++)
        {
            Material? material = GetMaterial(in row, group.Slots[i]);
            if (material is not null)
            {
                _game.Graphics!.Meshes.SetMaterial(entity, i, material);
            }
        }
    }

    // What burnt is black, what shines glows, a variant goes before wear.
    private Material? GetMaterial(in PropRow row, int look)
    {
        PropFile file = row.Model.File;
        ref readonly PropLook paint = ref file.Looks[look];
        string path = paint.File;
        if (row.Variant >= 0 && file.Variants[row.Variant].Files[look].Length > 0)
        {
            path = file.Variants[row.Variant].Files[look];
        }
        else if (row.Wear >= 0.5f && paint.Worn.Length > 0)
        {
            path = paint.Worn;
        }

        if (row.Has(PropFlags.On))
        {
            for (int i = 0; i < file.Helpers.Length; i++)
            {
                if (file.Helpers[i].GlowLook == look)
                {
                    path = file.Helpers[i].GlowFile;
                }
            }
        }

        if (row.Has(PropFlags.Charred))
        {
            path = paint.Burnt;
            if (path.Length == 0)
            {
                path = PropsExtension.CharMaterial;
            }
        }

        return FindMaterial(path);
    }

    private int FindVariant(PropFile file, string name)
    {
        if (name.Length == 0)
        {
            return -1;
        }

        int variant = file.FindVariant(name);
        if (variant < 0)
        {
            _library.Warn(file.Path + " has no variant '" + name + "', so its plain looks are taken.");
        }

        return variant;
    }

    private static bool HasLight(PropFile file)
    {
        for (int i = 0; i < file.Helpers.Length; i++)
        {
            if (file.Helpers[i].Type == PropHelperType.Light)
            {
                return true;
            }
        }

        return false;
    }

    private static bool StartsOn(PropFile file, bool? asked)
    {
        bool on = false;
        for (int i = 0; i < file.Helpers.Length; i++)
        {
            on |= file.Helpers[i].Type == PropHelperType.Light && file.Helpers[i].IsOn;
        }

        if (asked.HasValue)
        {
            on = asked.Value && HasLight(file);
        }

        return on;
    }

    // Destroys now what props destroyed this frame left, as a scene unloaded and loaded again at once makes the same ids again
    // before the frame's end.
    private void DestroyDead()
    {
        if (_game.Entities.Destroyed.Length == 0)
        {
            return;
        }

        for (int row = _map.Count - 1; row >= 0; row--)
        {
            Entity entity = _map.GetEntity(row);
            if (!_game.Entities.IsAlive(entity))
            {
                Remove(entity);
            }
        }
    }

    private PropModel TakeModel(PropFile file)
    {
        PropModel? model;
        if (!_models.TryGetValue(file, out model))
        {
            MeshTable? meshes = null;
            if (_game.Graphics is not null)
            {
                meshes = _game.Engine.Graphics!.Meshes;
            }

            _madeModels++;
            model = new PropModel(file, _game.Physics.Shapes, meshes, Matter, _merge, _madeModels);
            _models.Add(file, model);
        }

        model.Users++;
        return model;
    }

    private void LeaveModel(PropModel model)
    {
        model.Users--;
        if (model.Users == 0)
        {
            _models.Remove(model.File);
            model.Release();
        }
    }
}
