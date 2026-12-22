using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;

namespace Straylight.Framework.Scenes;

/// <summary>
/// A scene, a copy or a batch of copies laid out before its entities exist: one place per entity, templates opened into their
/// parts, each placed copy's values laid over its template's, parents found and put before their children, and each kind's rows
/// gathered. Kept by the scene manager and reused, so spawning makes no garbage once it has grown.
/// </summary>
internal sealed class SceneBuild
{
    public string Path = string.Empty;
    public int Count;
    public EntityId[] Ids = new EntityId[64];
    public EntityId[] ParentIds = new EntityId[64];
    public int[] Parents = new int[64];
    public Entity[] OuterParents = new Entity[64];
    public string?[] Names = new string?[64];
    public SceneOriginType[] Origins = new SceneOriginType[64];
    public int[] Scopes = new int[64];
    public string?[] Templates = new string?[64];
    public bool[] HasPlace = new bool[64];
    public Transform[] Places = new Transform[64];
    public Entity[] Entities = new Entity[64];
    public BuildScope[] ScopeList = new BuildScope[8];
    public int ScopeCount;
    public readonly List<BuildKind> Kinds = new List<BuildKind>();
    public readonly List<string> Problems = new List<string>();

    /// <summary>The entries <see cref="LeaveOut"/> took out for a carried entity, then the ids of everything it took out.</summary>
    public readonly List<LeftOutEntry> LeftOut = new List<LeftOutEntry>();
    public readonly List<EntityId> LeftOutIds = new List<EntityId>();

    private readonly SceneManager _owner;
    private readonly Dictionary<string, BuildKind> _kindByName = new Dictionary<string, BuildKind>(StringComparer.Ordinal);
    private readonly Dictionary<EntityId, int> _placeOf = new Dictionary<EntityId, int>();
    private readonly List<KeyValuePair<string, JsonElement>> _rows = new List<KeyValuePair<string, JsonElement>>();
    private readonly BuildKind _transforms;

    /// <summary>The templates being opened, outermost first, so one placed in itself is seen.</summary>
    private readonly List<string> _open = new List<string>();
    private int[] _depth = new int[64];
    private int[] _order = new int[64];
    private int[] _newPlace = new int[64];

    public SceneBuild(SceneManager owner)
    {
        _owner = owner;
        _transforms = GetKind(SceneFile.TransformKey);
    }

    public void Begin(string path)
    {
        Path = path;
        for (int i = 0; i < Count; i++)
        {
            Names[i] = null;
            Templates[i] = null;
        }

        Count = 0;
        ScopeCount = 0;
        for (int i = 0; i < Kinds.Count; i++)
        {
            BuildKind kind = Kinds[i];
            Array.Clear(kind.Data, 0, kind.Count);
            kind.Count = 0;
        }

        Problems.Clear();
        LeftOut.Clear();
        LeftOutIds.Clear();
        _placeOf.Clear();
        AddScope(new BuildScope(EntityId.None, EntityId.None));
    }

    public BuildKind? FindKind(string name)
    {
        BuildKind? kind;
        if (_kindByName.TryGetValue(name, out kind) && kind.Count > 0)
        {
            return kind;
        }

        return null;
    }

    /// <summary>Every entry of a scene file, its placed templates opened.</summary>
    public void AddFile(SceneFile file, SceneOriginType origin)
    {
        for (int entry = 0; entry < file.Count; entry++)
        {
            AddEntry(file, entry, 0, origin, SceneOriginType.Part);
        }
    }

    /// <summary>
    /// A copy of a template whose root gets the id and stands at the place under its parent: the outer parent, or else the entity
    /// of <paramref name="parentId"/>, found among this build's or among those loaded.
    /// </summary>
    public int AddCopy(EntityTemplate template, EntityId rootId, Entity outerParent, EntityId parentId, in Transform place, SceneOriginType partOrigin)
    {
        int scope = AddScope(new BuildScope(rootId, template.Root));
        _open.Add(template.Path);
        CollectRows(template.File, template.RootEntry);
        _open.RemoveAt(_open.Count - 1);
        string? name = template.File.Names[template.RootEntry];
        int root = AddEntity(rootId, parentId, outerParent, name, SceneOriginType.Spawned, scope, template.Path);
        HasPlace[root] = true;
        Places[root] = place;
        AddParts(template, scope, partOrigin);
        return root;
    }

    /// <summary>An entity already made, as the only place, with one row to be read again; it stays under its parent.</summary>
    public void AddMade(Entity entity, EntityId id, string? name, Entity parent, string kind, JsonElement row)
    {
        _rows.Clear();
        _rows.Add(new KeyValuePair<string, JsonElement>(kind, row));
        int place = AddEntity(id, EntityId.None, parent, name, SceneOriginType.Authored, 0, null);
        _rows.Clear();
        Entities[place] = entity;
    }

    /// <summary>Takes out the entries the carried entities stand in for, with everything under them; before <see cref="Finish"/>.</summary>
    public void LeaveOut(HashSet<EntityId> carried)
    {
        Dictionary<EntityId, int> places = new Dictionary<EntityId, int>(Count);
        bool any = false;
        for (int place = 0; place < Count; place++)
        {
            if (Origins[place] != SceneOriginType.Carried)
            {
                places[Ids[place]] = place;
                any |= carried.Contains(Ids[place]);
            }
        }

        if (!any)
        {
            return;
        }

        int kept = 0;
        for (int place = 0; place < Count; place++)
        {
            if (Origins[place] == SceneOriginType.Carried || !IsUnder(place, carried, places))
            {
                _order[kept] = place;
                kept++;
                continue;
            }

            LeftOutIds.Add(Ids[place]);
            if (carried.Contains(Ids[place]))
            {
                LeftOutEntry entry = new LeftOutEntry();
                entry.Id = Ids[place];
                entry.Parent = ParentIds[place];
                FieldReader fields = FieldReader.Silent(_transforms.Data[place]);
                entry.Place = TransformKind.ReadPlace(in fields);
                LeftOut.Add(entry);
            }
        }

        Reorder(kept);
    }

    /// <summary>
    /// Finds every parent and puts parents before their children; false, with the problem, when two entities share an id. Given the
    /// entities that <paramref name="stay"/>, as a travel does, no other loaded one is taken for a parent.
    /// </summary>
    public bool Finish(EntityNames names, List<Entity>? stay, out string? problem)
    {
        problem = null;
        for (int place = 0; place < Count; place++)
        {
            if (!_placeOf.TryAdd(Ids[place], place))
            {
                problem = "two entities would have the id " + Ids[place].ToString() + ".";
                return false;
            }
        }

        bool ordered = true;
        for (int place = 0; place < Count; place++)
        {
            Parents[place] = -1;
            EntityId parentId = ParentIds[place];
            if (parentId.IsNone || !OuterParents[place].IsNone)
            {
                continue;
            }

            int parent;
            if (_placeOf.TryGetValue(parentId, out parent))
            {
                Parents[place] = parent;
                if (parent > place)
                {
                    ordered = false;
                }

                continue;
            }

            Entity loaded = names.Find(parentId);
            if (stay is not null && !stay.Contains(loaded))
            {
                loaded = Entity.None;
            }

            if (loaded.IsNone)
            {
                Problems.Add(Label(place) + ": its parent " + parentId.ToString() + " is not loaded; it is placed at the top.");
            }

            OuterParents[place] = loaded;
        }

        if (!ordered)
        {
            PutParentsFirst();
        }

        return true;
    }

    private void AddEntry(SceneFile file, int entry, int scopeIndex, SceneOriginType origin, SceneOriginType partOrigin)
    {
        BuildScope scope = ScopeList[scopeIndex];
        EntityId id = scope.Map(file.Ids[entry]);
        EntityId parentId = scope.Map(file.Parents[entry]);
        string? templatePath = file.Templates[entry];
        EntityTemplate? template = null;
        if (templatePath is not null)
        {
            template = FindTemplate(templatePath);
        }

        CollectRows(file, entry);
        string? name = file.Names[entry];
        int entityScope = scopeIndex;
        if (template is not null)
        {
            if (name is null)
            {
                name = template.File.Names[template.RootEntry];
            }

            entityScope = AddScope(new BuildScope(id, template.Root));
        }

        AddEntity(id, parentId, Entity.None, name, origin, entityScope, templatePath);
        if (template is not null)
        {
            AddParts(template, entityScope, partOrigin);
        }
    }

    // A copy's parts: every entry of its template but the root, and the parts of the template its root was placed from, if any.
    private void AddParts(EntityTemplate template, int scopeIndex, SceneOriginType partOrigin)
    {
        _open.Add(template.Path);
        SceneFile file = template.File;
        for (int entry = 0; entry < file.Count; entry++)
        {
            if (entry != template.RootEntry)
            {
                AddEntry(file, entry, scopeIndex, partOrigin, partOrigin);
            }
        }

        string? inner = file.Templates[template.RootEntry];
        EntityTemplate? under = null;
        if (inner is not null)
        {
            under = FindTemplate(inner);
        }

        if (under is not null)
        {
            EntityId rootId = ScopeList[scopeIndex].Base;
            int scope = AddScope(new BuildScope(rootId, under.Root));
            AddParts(under, scope, partOrigin);
        }

        _open.RemoveAt(_open.Count - 1);
    }

    // The entry's rows, laid over the rows of the template it was placed from, into _rows.
    private void CollectRows(SceneFile file, int entry)
    {
        _rows.Clear();
        CollectInto(file, entry);
    }

    private void CollectInto(SceneFile file, int entry)
    {
        string? templatePath = file.Templates[entry];
        if (templatePath is not null)
        {
            EntityTemplate? template = FindTemplate(templatePath);
            if (template is not null)
            {
                _open.Add(template.Path);
                CollectInto(template.File, template.RootEntry);
                _open.RemoveAt(_open.Count - 1);
            }
        }

        ReadOnlySpan<int> kinds = file.GetKinds(entry);
        ReadOnlySpan<int> rows = file.GetRows(entry);
        ReadOnlySpan<SceneKindData> data = file.Kinds;
        for (int i = 0; i < kinds.Length; i++)
        {
            SceneKindData kind = data[kinds[i]];
            JsonElement row = kind.Data[rows[i]];
            int found = -1;
            for (int j = 0; j < _rows.Count; j++)
            {
                if (string.Equals(_rows[j].Key, kind.Kind, StringComparison.Ordinal))
                {
                    found = j;
                    break;
                }
            }

            if (found < 0)
            {
                _rows.Add(new KeyValuePair<string, JsonElement>(kind.Kind, row));
            }
            else
            {
                JsonElement merged = JsonFiles.Merge(_rows[found].Value, row);
                _rows[found] = new KeyValuePair<string, JsonElement>(kind.Kind, merged);
            }
        }
    }

    // The template, or null, told once a load, when it can't be read or is placed in itself.
    private EntityTemplate? FindTemplate(string path)
    {
        EntityTemplate? template;
        string? problem;
        if (_owner.TryGetTemplate(path, out template, out problem))
        {
            int open = _open.IndexOf(template!.Path);
            if (open < 0)
            {
                return template;
            }

            List<string> chain = _open.GetRange(open, _open.Count - open);
            problem = path + ": the template is placed in itself, so it is left out there: " + string.Join(" > ", chain) + " > " + path + ".";
        }

        if (!Problems.Contains(problem!))
        {
            Problems.Add(problem!);
        }

        return null;
    }

    // One entity with the rows in _rows; every entity gets a transform row, an undefined one when it has none.
    private int AddEntity(EntityId id, EntityId parentId, Entity outerParent, string? name, SceneOriginType origin, int scope, string? template)
    {
        if (Count == Ids.Length)
        {
            Grow();
        }

        int place = Count;
        Count++;
        Ids[place] = id;
        ParentIds[place] = parentId;
        Parents[place] = -1;
        OuterParents[place] = outerParent;
        Names[place] = name;
        Origins[place] = origin;
        Scopes[place] = scope;
        Templates[place] = template;
        HasPlace[place] = false;
        Entities[place] = Entity.None;
        JsonElement transform = default;
        for (int i = 0; i < _rows.Count; i++)
        {
            KeyValuePair<string, JsonElement> row = _rows[i];
            if (string.Equals(row.Key, SceneFile.TransformKey, StringComparison.Ordinal))
            {
                transform = row.Value;
                continue;
            }

            BuildKind kind = GetKind(row.Key);
            kind.Add(place, row.Value);
        }

        _transforms.Add(place, transform);
        return place;
    }

    private BuildKind GetKind(string name)
    {
        BuildKind? kind;
        if (!_kindByName.TryGetValue(name, out kind))
        {
            kind = new BuildKind(name);
            _kindByName.Add(name, kind);
            Kinds.Add(kind);
        }

        return kind;
    }

    private int AddScope(BuildScope scope)
    {
        if (ScopeCount == ScopeList.Length)
        {
            Array.Resize(ref ScopeList, ScopeCount * 2);
        }

        ScopeList[ScopeCount] = scope;
        ScopeCount++;
        return ScopeCount - 1;
    }

    private string Label(int place)
    {
        string? name = Names[place];
        if (name is null)
        {
            return Ids[place].ToString();
        }

        return name + " (" + Ids[place].ToString() + ")";
    }

    // Orders places by their depth in the tree (a stable counting sort), so parents come before children; a loop of parents is cut.
    private void PutParentsFirst()
    {
        int count = Count;
        int[] depth = _depth;
        for (int place = 0; place < count; place++)
        {
            depth[place] = -1;
        }

        int deepest = 0;
        for (int place = 0; place < count; place++)
        {
            int found = DepthOf(place);
            if (found > deepest)
            {
                deepest = found;
            }
        }

        int[] starts = new int[deepest + 2];
        for (int place = 0; place < count; place++)
        {
            starts[depth[place] + 1]++;
        }

        for (int level = 1; level < starts.Length; level++)
        {
            starts[level] += starts[level - 1];
        }

        for (int place = 0; place < count; place++)
        {
            int at = starts[depth[place]];
            starts[depth[place]] = at + 1;
            _order[at] = place;
        }

        Reorder(count);
    }

    // Whether the entry, or one it stands under in the file, is one of the carried.
    private bool IsUnder(int place, HashSet<EntityId> carried, Dictionary<EntityId, int> places)
    {
        int at = place;
        for (int steps = 0; steps < Count; steps++)
        {
            if (carried.Contains(Ids[at]))
            {
                return true;
            }

            if (!places.TryGetValue(ParentIds[at], out at))
            {
                return false;
            }
        }

        return false;
    }

    // The places as _order lists them, the first that many; the others go, with their rows.
    private void Reorder(int count)
    {
        int[] order = _order;
        int[] newPlace = _newPlace;
        Array.Fill(newPlace, -1, 0, Count);
        for (int at = 0; at < count; at++)
        {
            newPlace[order[at]] = at;
        }

        Permute(Ids, order, count);
        Permute(ParentIds, order, count);
        Permute(OuterParents, order, count);
        Permute(Names, order, count);
        Permute(Origins, order, count);
        Permute(Scopes, order, count);
        Permute(Templates, order, count);
        Permute(HasPlace, order, count);
        Permute(Places, order, count);
        Permute(Parents, order, count);
        for (int place = 0; place < count; place++)
        {
            int parent = Parents[place];
            if (parent >= 0)
            {
                Parents[place] = newPlace[parent];
            }
        }

        for (int i = 0; i < Kinds.Count; i++)
        {
            BuildKind kind = Kinds[i];
            int rows = 0;
            for (int row = 0; row < kind.Count; row++)
            {
                int at = newPlace[kind.Places[row]];
                if (at >= 0)
                {
                    kind.Places[rows] = at;
                    kind.Data[rows] = kind.Data[row];
                    rows++;
                }
            }

            Array.Clear(kind.Data, rows, kind.Count - rows);
            kind.Count = rows;
            Array.Sort(kind.Places, kind.Data, 0, rows);
        }

        Count = count;
    }

    private int DepthOf(int start)
    {
        // Walk up to the first entity whose depth is known, then give depths on the way back down.
        int place = start;
        int steps = 0;
        while (place >= 0 && _depth[place] < 0)
        {
            _depth[place] = -2 - steps;
            int parent = Parents[place];
            if (parent >= 0 && _depth[parent] <= -2)
            {
                Problems.Add(Label(place) + ": its parents form a loop; it is placed at the top.");
                Parents[place] = -1;
                OuterParents[place] = Entity.None;
                parent = -1;
            }

            place = parent;
            steps++;
        }

        int above = -1;
        if (place >= 0)
        {
            above = _depth[place];
        }

        int top = start;
        int[] chain = new int[steps];
        for (int i = 0; i < steps; i++)
        {
            chain[i] = top;
            top = Parents[top];
        }

        for (int i = steps - 1; i >= 0; i--)
        {
            above++;
            _depth[chain[i]] = above;
        }

        return _depth[start];
    }

    private static void Permute<T>(T[] values, int[] order, int count)
    {
        T[] copy = new T[count];
        for (int i = 0; i < count; i++)
        {
            copy[i] = values[order[i]];
        }

        Array.Copy(copy, values, count);
    }

    private void Grow()
    {
        int size = Ids.Length * 2;
        Array.Resize(ref Ids, size);
        Array.Resize(ref ParentIds, size);
        Array.Resize(ref Parents, size);
        Array.Resize(ref OuterParents, size);
        Array.Resize(ref Names, size);
        Array.Resize(ref Origins, size);
        Array.Resize(ref Scopes, size);
        Array.Resize(ref Templates, size);
        Array.Resize(ref HasPlace, size);
        Array.Resize(ref Places, size);
        Array.Resize(ref Entities, size);
        Array.Resize(ref _depth, size);
        Array.Resize(ref _order, size);
        Array.Resize(ref _newPlace, size);
    }
}
