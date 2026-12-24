using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Animation;
using Straylight.Framework.Animation.Timelines;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Acts.Files;

/// <summary>Reads an act from its JSON; what is wrong is told and left out, a version with a role, a lane or a place that makes no sense as a whole.</summary>
internal sealed class ActFileReader
{
    private const float MostMetres = 20;

    private static readonly string[] Sources = new string[] { "instigator", "target", "given", "found" };

    private static readonly string[] Leaves = new string[] { "stop", "carryOn", "close" };

    private static readonly string[] Needs = new string[] { "distance", "side", "heights", "backed", "beside" };

    private static readonly string[] Sides = new string[] { "front", "right", "behind", "left" };

    private readonly RuleTypes _rules;
    private readonly AnimationReader _animations;
    private readonly List<string> _problems;
    private readonly ActFile _file = new ActFile();

    private ActFileReader(string path, RuleTypes rules, AnimationReader animations, List<string> problems)
    {
        _file.Path = path;
        _rules = rules;
        _animations = animations;
        _problems = problems;
    }

    /// <summary>The act of the data; null, and told, for one nobody can play.</summary>
    public static ActFile? Read(JsonElement data, string path, RuleTypes rules, AnimationReader animations, List<string> problems)
    {
        ActFileReader reader = new ActFileReader(path, rules, animations, problems);
        FieldReader fields = FieldReader.ForFile(data, path, problems);
        bool isRead = reader.Read(fields);
        fields.TellUnread();
        return isRead ? reader._file : null;
    }

    private bool Read(FieldReader fields)
    {
        _file.Tag = fields.Tag("tag"u8, _rules.Tags);
        _file.Patience = fields.Number("patience"u8, 0, 0, 3600);
        List<ActRole> roles = new List<ActRole>();
        ReadRoles(fields, "roles"u8, false, ActFile.MostPeople, roles);
        _file.People = roles.Count;
        ReadRoles(fields, "things"u8, true, ActFile.MostRoles - roles.Count, roles);
        _file.Roles = roles.ToArray();
        if (_file.People < 2)
        {
            _problems.Add(_file.Path + " has fewer than two roles, so nobody can play it.");
            return false;
        }

        if (roles[0].IsOptional || roles[0].Leave != ActLeaveType.Stop)
        {
            _problems.Add(_file.Path + ": the first role, " + roles[0].Name + ", leads: the act needs it and ends when it leaves.");
            roles[0].IsOptional = false;
            roles[0].Leave = ActLeaveType.Stop;
        }

        ReadSpot(fields.Inside("spot"u8));
        JsonElement list;
        List<ActVersion> versions = new List<ActVersion>();
        if (fields.TryGetList("versions"u8, out list))
        {
            foreach (JsonElement item in list.EnumerateArray())
            {
                if (versions.Count == ActFile.MostVersions)
                {
                    _problems.Add(_file.Path + " has more than " + ActFile.MostVersions + " versions; those after are left out.");
                    break;
                }

                FieldReader version = fields.Over(item, _file.Path);
                ActVersion? read = ReadVersion(version);
                if (read is not null)
                {
                    versions.Add(read);
                }
            }
        }

        _file.Versions = versions.ToArray();
        if (versions.Count == 0)
        {
            _problems.Add(_file.Path + " has no version that can play.");
        }

        return versions.Count > 0;
    }

    private void ReadRoles(FieldReader fields, ReadOnlySpan<byte> name, bool areThings, int most, List<ActRole> roles)
    {
        JsonElement list;
        if (!fields.TryGetList(name, out list))
        {
            return;
        }

        int count = 0;
        foreach (JsonElement item in list.EnumerateArray())
        {
            if (count == most)
            {
                _problems.Add(_file.Path + " has more than " + most + " of its " + (areThings ? "things" : "roles") + "; those after are left out.");
                return;
            }

            FieldReader role = fields.Over(item, _file.Path + "'s role");
            ActRole read = new ActRole();
            read.Name = role.Text("name"u8, string.Empty);
            read.IsThing = areThings;
            read.From = (ActSourceType)role.Word("from"u8, Sources, areThings ? (int)ActSourceType.Given : count);
            read.Accepts = role.Tag("accepts"u8, _rules.Tags);
            read.Within = role.Number("within"u8, read.Within, 0.5f, 100);
            read.IsOptional = role.Switch("optional"u8, false);
            read.Leave = (ActLeaveType)role.Word("leave"u8, Leaves, 0);
            bool isTaken = read.Name == ActFile.SpotName;
            for (int i = 0; i < roles.Count; i++)
            {
                isTaken |= roles[i].Name == read.Name;
            }

            if (read.Name.Length == 0 || isTaken)
            {
                _problems.Add(_file.Path + " has a role without a name of its own, so it is left out.");
                continue;
            }

            if (read.From == ActSourceType.Found && read.Accepts.IsNone)
            {
                _problems.Add(_file.Path + ": " + read.Name + " is to be found, and accepts no tag to find one by.");
            }

            roles.Add(read);
            count++;
        }
    }

    private void ReadSpot(FieldReader fields)
    {
        ActSpot spot = _file.Spot;
        string at = fields.Text("at"u8, string.Empty);
        if (at.Length > 0 && at != "between")
        {
            spot.At = FindRole(at, "the spot is at");
        }

        spot.Place = fields.Text("place"u8, string.Empty);
        spot.Turns = fields.Switch("turns"u8, false);
        spot.TurnToPicture = fields.Number("turnToPicture"u8, 0, 0, 90);
        string follows = fields.Text("follows"u8, string.Empty);
        if (follows.Length > 0)
        {
            spot.Follows = FindRole(follows, "the spot follows");
        }
    }

    private ActVersion? ReadVersion(FieldReader fields)
    {
        ActVersion version = new ActVersion();
        version.Name = fields.Text("name"u8, "Usual");
        int before = _problems.Count;
        version.Level = fields.Number("level"u8, ActVersion.UsualLevel, 0, 5);
        ReadWhen(fields.Inside("when"u8), version);
        ReadMeets(fields.Inside("meets"u8), version);
        ReadRing(fields.Inside("ring"u8), version);
        ReadMarks(fields.Inside("marks"u8), version);
        ReadNeeds(fields, version);
        Timeline? enter = ReadTimeline(fields, "enter", version, TimelineEnd.Return);
        version.Hold = ReadTimeline(fields, "hold", version, TimelineEnd.Loop);
        version.Leave = ReadTimeline(fields, "leave", version, TimelineEnd.Return);
        if (enter is null)
        {
            _problems.Add(_file.Path + ": the version " + version.Name + " has no enter to begin with.");
        }

        if (_problems.Count > before)
        {
            _problems.Add(_file.Path + ": the version " + version.Name + " is left out.");
            return null;
        }

        version.Enter = enter!;
        if (version.Hold is not null)
        {
            version.Enter.File.AtEnd = TimelineEnd.Hold;
        }

        return version;
    }

    private void ReadWhen(FieldReader fields, ActVersion version)
    {
        version.When = new ConditionSet[_file.Roles.Length];
        for (int i = 0; i < _file.Roles.Length; i++)
        {
            byte[] name = System.Text.Encoding.UTF8.GetBytes(_file.Roles[i].Name);
            version.When[i] = fields.Conditions(name, _rules, out _);
        }

        TellOthers(fields, version, "asks something of");
    }

    private void ReadMarks(FieldReader fields, ActVersion version)
    {
        version.Marks = new ActMark[_file.Roles.Length];
        for (int i = 0; i < _file.Roles.Length; i++)
        {
            ActRole role = _file.Roles[i];
            version.Marks[i].FitLimb = string.Empty;
            byte[] name = System.Text.Encoding.UTF8.GetBytes(role.Name);
            JsonElement value;
            if (fields.TryGet(name, out value))
            {
                version.Marks[i] = ReadMark(fields.Inside(name), version);
            }
            else if (!role.IsThing && Array.IndexOf(version.Ring, i) < 0)
            {
                _problems.Add(_file.Path + ": the version " + version.Name + " has no mark for " + role.Name + ".");
            }
        }

        TellOthers(fields, version, "has a mark for");
    }

    private ActMark ReadMark(FieldReader fields, ActVersion version)
    {
        ActMark mark = new ActMark();
        mark.IsSet = true;
        mark.At = ReadAt(fields);
        mark.Height = fields.Number("height"u8, 0, -MostMetres, MostMetres);
        mark.Facing = float.DegreesToRadians(fields.Number("facing"u8, 0, -360, 360));
        mark.Stays = fields.Switch("stays"u8, false);
        FieldReader fit = fields.Inside("fit"u8);
        mark.FitLimb = fit.Text("limb"u8, string.Empty);
        if (mark.FitLimb.Length > 0)
        {
            string meet = fit.Text("meet"u8, string.Empty);
            mark.FitMeet = version.FindMeet(meet);
            if (mark.FitMeet < 0)
            {
                _problems.Add(_file.Path + ": the version " + version.Name + " fits a mark to the meet " + meet + ", which it hasn't.");
            }
        }

        return mark;
    }

    private void ReadMeets(FieldReader fields, ActVersion version)
    {
        if (!fields.IsObject)
        {
            return;
        }

        List<ActMeet> meets = new List<ActMeet>();
        foreach (JsonProperty property in fields.Data.EnumerateObject())
        {
            FieldReader inside = fields.Over(property.Value, fields.Where + "'s " + property.Name);
            ActMeet meet = new ActMeet();
            meet.Name = property.Name;
            meet.At = ReadAt(inside);
            meet.Height = inside.Number("height"u8, 0, -MostMetres, MostMetres);
            meet.Joint = inside.Text("joint"u8, string.Empty);
            meet.Of = ReadRoleList(inside, "of"u8, version);
            meet.On = ReadThing(inside, meet, version);
            byte[] name = System.Text.Encoding.UTF8.GetBytes(property.Name);
            fields.Skip(name);
            meets.Add(meet);
        }

        version.Meets = meets.ToArray();
    }

    private int ReadThing(FieldReader fields, ActMeet meet, ActVersion version)
    {
        string name = fields.Text("on"u8, string.Empty);
        if (name.Length == 0)
        {
            return -1;
        }

        int role = _file.FindRole(name);
        if (role < _file.People)
        {
            _problems.Add(_file.Path + ": the version " + version.Name + " has the meet " + meet.Name + " on " + name + ", which is none of its things.");
            return -1;
        }

        return role;
    }

    private void ReadRing(FieldReader fields, ActVersion version)
    {
        version.RingRadius = fields.Number("radius"u8, 1.4f, 0.3f, MostMetres);
        version.Ring = ReadRoleList(fields, "roles"u8, version);
    }

    private void ReadNeeds(FieldReader fields, ActVersion version)
    {
        JsonElement list;
        if (!fields.TryGetList("needs"u8, out list))
        {
            return;
        }

        List<ActNeed> needs = new List<ActNeed>();
        foreach (JsonElement item in list.EnumerateArray())
        {
            FieldReader inside = fields.Over(item, fields.Where + "'s need");
            ActNeed need = new ActNeed();
            need.Type = (ActNeedType)inside.Word("need"u8, Needs, 0);
            string of = inside.Text("of"u8, _file.Roles[0].Name);
            string against = inside.Text("against"u8, _file.Roles[1].Name);
            need.Role = FindRole(of, "a need is of");
            need.Other = FindRole(against, "a need is against");
            need.From = inside.Number("from"u8, -MostMetres, -MostMetres, MostMetres);
            need.To = inside.Number("to"u8, need.Type == ActNeedType.Backed ? 0.6f : 2, -MostMetres, MostMetres);
            need.Tag = inside.Tag("tag"u8, _rules.Tags);
            if (need.Type == ActNeedType.Side)
            {
                need.From = 90 * inside.Word("at"u8, Sides, 0);
                need.To = inside.Number("within"u8, 45, 1, 180);
            }

            needs.Add(need);
        }

        version.Needs = needs.ToArray();
    }

    // The bindings are the roles', so the file names none, and what happens at the end is the part's own.
    private Timeline? ReadTimeline(FieldReader fields, string name, ActVersion version, TimelineEnd end)
    {
        JsonElement data;
        byte[] field = System.Text.Encoding.UTF8.GetBytes(name);
        if (!fields.TryGet(field, out data))
        {
            return null;
        }

        TimelineFile file = new TimelineFile();
        if (data.ValueKind != JsonValueKind.Object)
        {
            fields.Tell(field, "is no timeline.");
            return null;
        }

        int before = _animations.Problems.Count;
        file.Read(data, _animations);
        for (int i = before; i < _animations.Problems.Count; i++)
        {
            _problems.Add(_animations.Problems[i]);
        }

        file.AtEnd = end;
        file.Bindings.Clear();
        for (int i = 0; i < _file.Roles.Length; i++)
        {
            file.Bindings.Add(MakeBinding(_file.Roles[i].Name, i == 0));
        }

        file.Bindings.Add(MakeBinding(ActFile.SpotName, false));
        try
        {
            Timeline made = Timeline.Compile(_file.Path + "/" + version.Name + "/" + name, file, null, null);
            for (int i = 0; i < made.Problems.Count; i++)
            {
                _problems.Add(_file.Path + ": " + made.Problems[i].Text);
            }

            return made;
        }
        catch (InvalidDataException exception)
        {
            _problems.Add(exception.Message);
            return null;
        }
    }

    private static TimelineBinding MakeBinding(string name, bool isLead)
    {
        TimelineBinding binding = new TimelineBinding();
        binding.Name = name;
        if (isLead)
        {
            binding.Source = TimelineBindingSource.Player;
        }

        return binding;
    }

    private int[] ReadRoleList(FieldReader fields, ReadOnlySpan<byte> name, ActVersion version)
    {
        List<string> names = new List<string>();
        fields.Texts(name, names);
        int[] roles = new int[names.Count];
        for (int i = 0; i < roles.Length; i++)
        {
            roles[i] = FindRole(names[i], "the version " + version.Name + " names");
        }

        return roles;
    }

    private static Vector2 ReadAt(FieldReader fields)
    {
        Span<float> numbers = stackalloc float[2];
        numbers.Clear();
        fields.Numbers("at"u8, numbers);
        return new Vector2(Math.Clamp(numbers[0], -MostMetres, MostMetres), Math.Clamp(numbers[1], -MostMetres, MostMetres));
    }

    private int FindRole(string name, string why)
    {
        int role = _file.FindRole(name);
        if (role < 0)
        {
            _problems.Add(_file.Path + ": " + why + " " + name + ", which is no role of it.");
            return 0;
        }

        return role;
    }

    private void TellOthers(FieldReader fields, ActVersion version, string what)
    {
        if (!fields.IsObject)
        {
            return;
        }

        foreach (JsonProperty property in fields.Data.EnumerateObject())
        {
            if (_file.FindRole(property.Name) < 0)
            {
                _problems.Add(_file.Path + ": the version " + version.Name + " " + what + " " + property.Name + ", which is no role of it.");
            }
        }
    }
}
