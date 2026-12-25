using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json.Nodes;

using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Acts;
using Straylight.Editor.Creations;
using Straylight.Extensions.Acts.Files;

namespace Straylight.Editor.Acts;

/// <summary>The roles, the things, the points where hands meet and the versions: listed, added, taken out and named anew, everywhere the act names them.</summary>
public sealed partial class ActEditorViewModel
{
    private const string RoleStart = "role.";
    private const string MeetStart = "meet.";
    private const string NewRole = "Helper";
    private const string NewThing = "Thing";
    private const string NewMeet = "Point";
    private const string NewVersion = "Version";
    private const float Apart = 0.8f;

    private string _partsListed = string.Empty;

    /// <summary>The people, then the things.</summary>
    public IReadOnlyList<ActRoleRow> Roles { get; private set; } = Array.Empty<ActRoleRow>();

    public IReadOnlyList<ActVersionRow> Versions { get; private set; } = Array.Empty<ActVersionRow>();

    public IRelayCommand AddRoleCommand { get; }

    public IRelayCommand AddThingCommand { get; }

    public IRelayCommand AddMeetCommand { get; }

    public IRelayCommand AddVersionCommand { get; }

    public IRelayCommand RemoveVersionCommand { get; }

    public IRelayCommand RemoveCommand { get; }

    /// <summary>The version shown, by its place in the file.</summary>
    public int VersionIndex
    {
        get { return _version; }
        set
        {
            if (_isShowing || value < 0 || value >= Versions.Count || value == _version)
            {
                return;
            }

            string chosen = Part is null ? string.Empty : Part.Id;
            _version = value;
            Read();
            Choose(chosen);
        }
    }

    public string VersionName
    {
        get
        {
            JsonObject? version = Version;
            return version is null ? string.Empty : NameOf(version, "Usual");
        }
        set
        {
            string name = value.Trim();
            JsonObject? version = Version;
            if (version is null || name.Length == 0 || HasVersion(name))
            {
                OnPropertyChanged(nameof(VersionName));
                return;
            }

            version["name"] = name;
            Hold();
        }
    }

    public bool CanRemoveVersion
    {
        get { return Versions.Count > 1; }
    }

    public int ChosenRole
    {
        get { return FindChosen(RoleStart); }
    }

    public int ChosenMeet
    {
        get { return FindChosen(MeetStart); }
    }

    public bool IsRoleChosen
    {
        get { return ChosenRole >= 0; }
    }

    public bool IsPersonChosen
    {
        get { return ChosenRow is not null && !ChosenRow.IsThing; }
    }

    public bool IsMeetChosen
    {
        get { return ChosenMeet >= 0; }
    }

    public ActRoleRow? ChosenRow
    {
        get { return FindRow(ChosenRole); }
    }

    /// <summary>Whether what is chosen can go: anything but the one who leads and whoever is needed to make two.</summary>
    public bool CanRemove
    {
        get
        {
            ActRoleRow? row = ChosenRow;
            if (row is null)
            {
                return IsMeetChosen;
            }

            return row.IsThing || (row.Index > 0 && _file!.People > 2);
        }
    }

    private JsonObject? Version
    {
        get
        {
            JsonArray? versions = Fields["versions"] as JsonArray;
            if (versions is null || _version < 0 || _version >= versions.Count)
            {
                return null;
            }

            return versions[_version] as JsonObject;
        }
    }

    public void ChooseRole(int role)
    {
        ActRoleRow? row = FindRow(role);
        Choose(row is null ? string.Empty : RoleStart + row.Name);
    }

    public void ChooseMeet(int meet)
    {
        Choose(MeetStart + _file!.Versions[_shown].Meets[meet].Name);
    }

    private int FindChosen(string start)
    {
        if (Part is null || _file is null || !Part.Id.StartsWith(start, StringComparison.Ordinal))
        {
            return -1;
        }

        string name = Part.Id.Substring(start.Length);
        if (start == RoleStart)
        {
            return _file.FindRole(name);
        }

        return _shown < 0 ? -1 : _file.Versions[_shown].FindMeet(name);
    }

    private void ListRoles()
    {
        List<string> names = new List<string>();
        int people = AddNames("roles", names);
        AddNames("things", names);
        bool isSame = names.Count == Roles.Count;
        for (int i = 0; isSame && i < names.Count; i++)
        {
            isSame = Roles[i].Name == names[i] && Roles[i].IsThing == (i >= people);
        }

        if (isSame)
        {
            return;
        }

        ActRoleRow[] rows = new ActRoleRow[names.Count];
        for (int i = 0; i < rows.Length; i++)
        {
            rows[i] = MakeRow(names[i], i, i >= people);
        }

        Roles = rows;
    }

    // Whoever stood in for the role goes on; a new one gets the next who fits.
    private ActRoleRow MakeRow(string name, int index, bool isThing)
    {
        JsonObject? role = FindRole(name);
        string tag = role is null ? string.Empty : ReadText(role, "accepts", string.Empty);
        List<ActStandIn> choices = isThing ? ActStandIns.SortThings(_things, name) : ActStandIns.SortPeople(_people, tag);
        int standIn = choices.Count == 0 ? -1 : index % choices.Count;
        if (isThing)
        {
            standIn = 0;
        }

        ActRoleRow? before = null;
        for (int i = 0; i < Roles.Count; i++)
        {
            if (Roles[i].Name == name && Roles[i].StandIn is not null)
            {
                standIn = choices.IndexOf(Roles[i].StandIn!);
                before = Roles[i];
            }
        }

        ActRoleRow row = new ActRoleRow(this, name, index, isThing, choices, standIn);
        if (before is not null)
        {
            row.Size = before.Size;
            row.GhostSize = before.GhostSize;
            row.HasGhost = before.HasGhost;
        }

        return row;
    }

    private int AddNames(string field, List<string> names)
    {
        JsonArray? list = Fields[field] as JsonArray;
        for (int i = 0; list is not null && i < list.Count; i++)
        {
            JsonObject? role = list[i] as JsonObject;
            if (role is not null)
            {
                names.Add(NameOf(role, string.Empty));
            }
        }

        return names.Count;
    }

    private JsonObject? FindRole(string name)
    {
        JsonObject? role = FindNamed(Fields["roles"] as JsonArray, name);
        if (role is null)
        {
            role = FindNamed(Fields["things"] as JsonArray, name);
        }

        return role;
    }

    private static JsonObject? FindNamed(JsonArray? list, string name)
    {
        for (int i = 0; list is not null && i < list.Count; i++)
        {
            JsonObject? item = list[i] as JsonObject;
            if (item is not null && NameOf(item, string.Empty) == name)
            {
                return item;
            }
        }

        return null;
    }

    private void ListVersions()
    {
        JsonArray? versions = Fields["versions"] as JsonArray;
        int count = versions is null ? 0 : versions.Count;
        _version = Math.Clamp(_version, 0, Math.Max(count - 1, 0));
        bool isSame = Versions.Count == count;
        ActVersionRow[] rows = new ActVersionRow[count];
        for (int i = 0; i < count; i++)
        {
            JsonObject? version = versions![i] as JsonObject;
            string name = version is null ? string.Empty : NameOf(version, "Usual");
            rows[i] = new ActVersionRow(name);
            isSame = isSame && Versions[i].Name == name;
        }

        if (!isSame)
        {
            Versions = rows;
        }
    }

    // The outliner's rows, listed anew only when one came, went or is called otherwise, so a drag keeps what is chosen.
    private void ListParts()
    {
        List<CreationPart> parts = new List<CreationPart>();
        for (int i = 0; i < Roles.Count; i++)
        {
            string note = Roles[i].IsThing ? "thing" : string.Empty;
            if (i == 0)
            {
                note = "leads";
            }

            string icon = Roles[i].IsThing ? nameof(LucideIcons.Prop) : nameof(LucideIcons.Person);
            parts.Add(new CreationPart(RoleStart + Roles[i].Name, Roles[i].Name, icon, note, 0));
        }

        JsonObject? meets = Version?["meets"] as JsonObject;
        if (meets is not null)
        {
            foreach (KeyValuePair<string, JsonNode?> meet in meets)
            {
                parts.Add(new CreationPart(MeetStart + meet.Key, meet.Key, nameof(LucideIcons.Hand), "where hands meet", 0));
            }
        }

        string listed = string.Empty;
        for (int i = 0; i < parts.Count; i++)
        {
            listed += parts[i].Id + "\n";
        }

        if (listed == _partsListed)
        {
            return;
        }

        string chosen = Part is null ? string.Empty : Part.Id;
        _partsListed = listed;
        Parts = parts;
        Choose(chosen);
    }

    private bool HasVersion(string name)
    {
        for (int i = 0; i < Versions.Count; i++)
        {
            if (Versions[i].Name == name)
            {
                return true;
            }
        }

        return false;
    }

    // Somebody new comes when they are given and is not missed when they aren't, so every version goes on playing.
    private void AddRole()
    {
        AddRole("roles", NewRole, 1);
    }

    private void AddThing()
    {
        AddRole("things", NewThing, 0.6f);
    }

    private void AddRole(string field, string usual, float apart)
    {
        List<string> taken = new List<string>();
        AddNames("roles", taken);
        AddNames("things", taken);
        taken.Add(ActFile.SpotName);
        string name = MakeName(usual, taken);
        JsonObject role = new JsonObject();
        role["name"] = name;
        role["from"] = "given";
        role["optional"] = true;
        JsonArray? list = Fields[field] as JsonArray;
        if (list is null)
        {
            list = new JsonArray();
            Fields[field] = list;
        }

        list.Add(role);
        JsonArray? versions = Fields["versions"] as JsonArray;
        for (int i = 0; versions is not null && i < versions.Count; i++)
        {
            JsonObject? version = versions[i] as JsonObject;
            if (version is not null)
            {
                JsonObject marks = Inside(version, "marks");
                marks[name] = FindFreeMark(marks, apart);
            }
        }

        Hold();
        Choose(RoleStart + name);
    }

    // A mark as far from the others as one stands from another, looking at the spot.
    private static JsonObject FindFreeMark(JsonObject marks, float apart)
    {
        List<Vector2> taken = new List<Vector2>();
        foreach (KeyValuePair<string, JsonNode?> mark in marks)
        {
            JsonObject? other = mark.Value as JsonObject;
            if (other is not null)
            {
                taken.Add(ReadAt(other));
            }
        }

        Vector2 best = new Vector2(apart, 0);
        bool isFound = false;
        for (int step = 0; step < 32 && !isFound; step++)
        {
            float angle = MathF.Tau * (step % 8) / 8;
            float far = apart + (0.4f * (step / 8));
            best = far * new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            isFound = true;
            for (int i = 0; i < taken.Count; i++)
            {
                isFound &= Vector2.Distance(best, taken[i]) >= Math.Min(Apart, apart);
            }
        }

        JsonObject free = new JsonObject();
        WriteAt(free, best);
        // Facing is from the spot's way toward its right, and the spot lies behind the mark's place.
        WriteDegrees(free, float.RadiansToDegrees(MathF.Atan2(best.X, -best.Y)));
        return free;
    }

    private void AddMeet()
    {
        JsonObject? version = Version;
        if (version is null)
        {
            return;
        }

        JsonObject meets = Inside(version, "meets");
        List<string> taken = new List<string>();
        foreach (KeyValuePair<string, JsonNode?> meet in meets)
        {
            taken.Add(meet.Key);
        }

        string name = MakeName(NewMeet, taken);
        JsonObject point = new JsonObject();
        point["at"] = new JsonArray(0, 0);
        point["height"] = 1.1;
        meets[name] = point;
        Hold();
        Choose(MeetStart + name);
    }

    // Another version begins as the one shown, before it: the first that fits plays.
    private void AddVersion()
    {
        JsonObject? version = Version;
        JsonArray? versions = Fields["versions"] as JsonArray;
        if (version is null || versions is null || versions.Count >= ActFile.MostVersions)
        {
            return;
        }

        List<string> taken = new List<string>();
        for (int i = 0; i < Versions.Count; i++)
        {
            taken.Add(Versions[i].Name);
        }

        JsonObject copy = (JsonObject)version.DeepClone();
        copy["name"] = MakeName(NewVersion, taken);
        versions.Insert(_version, copy);
        Hold();
    }

    private void RemoveVersion()
    {
        JsonArray? versions = Fields["versions"] as JsonArray;
        if (versions is null || versions.Count < 2)
        {
            return;
        }

        versions.RemoveAt(_version);
        Hold();
    }

    private void Remove()
    {
        if (!CanRemove)
        {
            return;
        }

        if (IsMeetChosen)
        {
            string meet = Part!.Name;
            Part = null;
            RemoveMeet(Version!, meet);
            Hold();
            return;
        }

        string name = ChosenRow!.Name;
        Part = null;
        RemoveNamed("roles", name);
        RemoveNamed("things", name);
        RemoveRoleFromSpot(name);
        JsonArray? versions = Fields["versions"] as JsonArray;
        for (int i = 0; versions is not null && i < versions.Count; i++)
        {
            JsonObject? version = versions[i] as JsonObject;
            if (version is not null)
            {
                RemoveRole(version, name);
            }
        }

        Hold();
    }

    private void RemoveNamed(string field, string name)
    {
        JsonArray? list = Fields[field] as JsonArray;
        JsonObject? item = FindNamed(list, name);
        if (item is null)
        {
            return;
        }

        list!.Remove(item);
        if (list.Count == 0)
        {
            Fields.Remove(field);
        }
    }

    private void RemoveRoleFromSpot(string name)
    {
        JsonObject? spot = Fields["spot"] as JsonObject;
        if (spot is null)
        {
            return;
        }

        if (ReadText(spot, "at", string.Empty) == name)
        {
            spot.Remove("at");
        }

        if (ReadText(spot, "follows", string.Empty) == name)
        {
            spot.Remove("follows");
        }
    }

    // Takes the role out of all a version says of it, and with it the points on it and the clips that go to it.
    private static void RemoveRole(JsonObject version, string name)
    {
        JsonObject? marks = version["marks"] as JsonObject;
        marks?.Remove(name);
        JsonObject? when = version["when"] as JsonObject;
        when?.Remove(name);
        JsonArray? needs = version["needs"] as JsonArray;
        for (int i = needs is null ? -1 : needs.Count - 1; i >= 0; i--)
        {
            JsonObject? need = needs![i] as JsonObject;
            if (need is not null && (ReadText(need, "of", string.Empty) == name || ReadText(need, "against", string.Empty) == name))
            {
                needs.RemoveAt(i);
            }
        }

        JsonObject? ring = version["ring"] as JsonObject;
        RemoveText(ring?["roles"] as JsonArray, name);
        List<string> gone = new List<string>();
        JsonObject? meets = version["meets"] as JsonObject;
        if (meets is not null)
        {
            foreach (KeyValuePair<string, JsonNode?> item in meets)
            {
                JsonObject? meet = item.Value as JsonObject;
                RemoveText(meet?["of"] as JsonArray, name);
                if (meet is not null && ReadText(meet, "on", string.Empty) == name)
                {
                    gone.Add(item.Key);
                }
            }
        }

        for (int i = 0; i < gone.Count; i++)
        {
            RemoveMeet(version, gone[i]);
        }

        RemoveClips(version, name, null);
    }

    private static void RemoveMeet(JsonObject version, string name)
    {
        JsonObject? meets = version["meets"] as JsonObject;
        meets?.Remove(name);
        JsonObject? marks = version["marks"] as JsonObject;
        if (marks is not null)
        {
            foreach (KeyValuePair<string, JsonNode?> item in marks)
            {
                JsonObject? mark = item.Value as JsonObject;
                JsonObject? fit = mark?["fit"] as JsonObject;
                if (fit is not null && ReadText(fit, "meet", string.Empty) == name)
                {
                    mark!.Remove("fit");
                }
            }
        }

        RemoveClips(version, ActFile.SpotName, name);
    }

    // The lanes of a role with all on them, and the clips of others that go to it or hold it; with a place, only the clips that go there.
    private static void RemoveClips(JsonObject version, string binding, string? place)
    {
        for (int part = 0; part < PartFields.Length; part++)
        {
            JsonObject? timeline = version[PartFields[part]] as JsonObject;
            JsonArray? lanes = timeline?["lanes"] as JsonArray;
            for (int i = lanes is null ? -1 : lanes.Count - 1; i >= 0; i--)
            {
                JsonObject? lane = lanes![i] as JsonObject;
                if (lane is null)
                {
                    continue;
                }

                if (place is null && ReadText(lane, "binding", string.Empty) == binding)
                {
                    lanes.RemoveAt(i);
                    continue;
                }

                JsonArray? clips = lane["clips"] as JsonArray;
                bool hadClips = clips is not null && clips.Count > 0;
                for (int j = clips is null ? -1 : clips.Count - 1; j >= 0; j--)
                {
                    JsonObject? clip = clips![j] as JsonObject;
                    if (clip is not null && GoesTo(clip, binding, place))
                    {
                        clips.RemoveAt(j);
                    }
                }

                if (hadClips && clips!.Count == 0)
                {
                    lanes.RemoveAt(i);
                }
            }
        }
    }

    private static bool GoesTo(JsonObject clip, string binding, string? place)
    {
        JsonObject? target = clip["target"] as JsonObject;
        bool isThere = target is not null && ReadText(target, "binding", string.Empty) == binding;
        if (place is not null)
        {
            return isThere && ReadText(target!, "place", string.Empty) == place;
        }

        return isThere || ReadText(clip, "item", string.Empty) == binding;
    }

    private static void RemoveText(JsonArray? list, string text)
    {
        for (int i = list is null ? -1 : list.Count - 1; i >= 0; i--)
        {
            JsonNode? item = list![i];
            if (item is not null && item.ToString() == text)
            {
                list.RemoveAt(i);
            }
        }
    }

    private void RenameRole(string name, string to)
    {
        JsonObject role = FindRole(name)!;
        role["name"] = to;
        JsonObject? spot = Fields["spot"] as JsonObject;
        RenameText(spot, "at", name, to);
        RenameText(spot, "follows", name, to);
        JsonArray? versions = Fields["versions"] as JsonArray;
        for (int i = 0; versions is not null && i < versions.Count; i++)
        {
            JsonObject? version = versions[i] as JsonObject;
            if (version is null)
            {
                continue;
            }

            RenameKey(version["marks"] as JsonObject, name, to);
            RenameKey(version["when"] as JsonObject, name, to);
            JsonArray? needs = version["needs"] as JsonArray;
            for (int j = 0; needs is not null && j < needs.Count; j++)
            {
                RenameText(needs[j] as JsonObject, "of", name, to);
                RenameText(needs[j] as JsonObject, "against", name, to);
            }

            JsonObject? ring = version["ring"] as JsonObject;
            RenameItem(ring?["roles"] as JsonArray, name, to);
            JsonObject? meets = version["meets"] as JsonObject;
            if (meets is not null)
            {
                foreach (KeyValuePair<string, JsonNode?> meet in meets)
                {
                    RenameItem((meet.Value as JsonObject)?["of"] as JsonArray, name, to);
                    RenameText(meet.Value as JsonObject, "on", name, to);
                }
            }

            RenameInLanes(version, "binding", name, null, to);
        }
    }

    private void RenameMeet(string name, string to)
    {
        JsonObject version = Version!;
        RenameKey(version["meets"] as JsonObject, name, to);
        JsonObject? marks = version["marks"] as JsonObject;
        if (marks is not null)
        {
            foreach (KeyValuePair<string, JsonNode?> mark in marks)
            {
                RenameText((mark.Value as JsonObject)?["fit"] as JsonObject, "meet", name, to);
            }
        }

        RenameInLanes(version, "place", ActFile.SpotName, name, to);
    }

    // The bindings of the name, or the places of the name on that binding.
    private static void RenameInLanes(JsonObject version, string field, string binding, string? place, string to)
    {
        for (int part = 0; part < PartFields.Length; part++)
        {
            JsonObject? timeline = version[PartFields[part]] as JsonObject;
            JsonArray? lanes = timeline?["lanes"] as JsonArray;
            for (int i = 0; lanes is not null && i < lanes.Count; i++)
            {
                JsonObject? lane = lanes[i] as JsonObject;
                if (place is null)
                {
                    RenameText(lane, field, binding, to);
                }

                JsonArray? clips = lane?["clips"] as JsonArray;
                for (int j = 0; clips is not null && j < clips.Count; j++)
                {
                    JsonObject? clip = clips[j] as JsonObject;
                    JsonObject? target = clip?["target"] as JsonObject;
                    if (place is null)
                    {
                        RenameText(target, field, binding, to);
                        RenameText(clip, "item", binding, to);
                    }
                    else if (target is not null && ReadText(target, "binding", string.Empty) == binding)
                    {
                        RenameText(target, field, place, to);
                    }
                }
            }
        }
    }

    private static void RenameText(JsonObject? fields, string field, string from, string to)
    {
        if (fields is not null && ReadText(fields, field, string.Empty) == from)
        {
            fields[field] = to;
        }
    }

    private static void RenameItem(JsonArray? list, string from, string to)
    {
        for (int i = 0; list is not null && i < list.Count; i++)
        {
            JsonNode? item = list[i];
            if (item is not null && item.ToString() == from)
            {
                list[i] = to;
            }
        }
    }

    // The fields stay in their order.
    private static void RenameKey(JsonObject? fields, string from, string to)
    {
        if (fields is null || !fields.ContainsKey(from))
        {
            return;
        }

        List<KeyValuePair<string, JsonNode?>> kept = new List<KeyValuePair<string, JsonNode?>>();
        foreach (KeyValuePair<string, JsonNode?> field in fields)
        {
            kept.Add(field);
        }

        fields.Clear();
        for (int i = 0; i < kept.Count; i++)
        {
            string name = kept[i].Key == from ? to : kept[i].Key;
            fields[name] = kept[i].Value;
        }
    }
}
