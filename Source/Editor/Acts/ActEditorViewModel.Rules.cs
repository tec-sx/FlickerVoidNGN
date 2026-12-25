using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;

using Straylight.Editor.Core.Inspector;
using Straylight.Extensions.Acts.Files;
using Straylight.Framework.Rules;

namespace Straylight.Editor.Acts;

/// <summary>What the version shown asks before it plays: who may take a role, where everybody stands, and the ring some of them stand in.</summary>
public sealed partial class ActEditorViewModel
{
    private const float LeastRadius = 0.3f;
    private const float UsualRadius = 1.4f;
    private const float RadiusStep = 0.05f;

    private string _rulesOf = string.Empty;
    private string _asked = string.Empty;

    /// <summary>Whom the conditions shown are asked of: whoever was chosen last.</summary>
    public string? Asked
    {
        get { return _asked; }
        set
        {
            if (!_isShowing && value is not null && value != _asked)
            {
                _asked = value;
                ReadRules();
                OnPropertyChanged(nameof(Asked));
                OnPropertyChanged(nameof(When));
            }
        }
    }

    public IReadOnlyList<string> RoleNames { get; private set; } = Array.Empty<string>();

    /// <summary>The conditions whoever takes the role has to meet; null in a view without a game.</summary>
    public JsonListFieldViewModel? When { get; private set; }

    /// <summary>What has to be so of where everybody stands.</summary>
    public JsonListFieldViewModel? Needs { get; private set; }

    /// <summary>How many conditions the version asks of others than the one shown, so none is missed.</summary>
    public string AskedOfOthers
    {
        get
        {
            string others = string.Empty;
            JsonObject? when = Version?["when"] as JsonObject;
            for (int i = 0; when is not null && i < RoleNames.Count; i++)
            {
                if (RoleNames[i] != _asked && when.ContainsKey(RoleNames[i]))
                {
                    others += others.Length == 0 ? RoleNames[i] : ", " + RoleNames[i];
                }
            }

            return others;
        }
    }

    public bool AsksOthers
    {
        get { return AskedOfOthers.Length > 0; }
    }

    /// <summary>How uneven the ground under the marks may be, in centimetres.</summary>
    public double Level
    {
        get
        {
            JsonObject? version = Version;
            double level = version is null ? ActVersion.UsualLevel : ReadNumber(version, "level", ActVersion.UsualLevel);
            return Math.Round(level * Centimetres, 1);
        }
        set
        {
            JsonObject? version = Version;
            if (version is not null)
            {
                WriteNumber(version, "level", Math.Round(value / Centimetres, 3), ActVersion.UsualLevel);
                Hold();
            }
        }
    }

    /// <summary>Whether the one chosen stands in the ring rather than on a mark of their own.</summary>
    public bool OnRing
    {
        get { return IsRoleChosen && IsOnRing(Part!.Name); }
        set
        {
            JsonObject? version = Version;
            if (!IsPersonChosen || version is null || value == OnRing)
            {
                return;
            }

            string name = Part!.Name;
            if (value)
            {
                JsonObject ring = Inside(version, "ring");
                JsonArray? roles = ring["roles"] as JsonArray;
                if (roles is null)
                {
                    roles = new JsonArray();
                    ring["roles"] = roles;
                }

                roles.Add(name);
                (version["marks"] as JsonObject)?.Remove(name);
            }
            else
            {
                // They keep where the ring had them.
                JsonObject mark = Inside(Inside(version, "marks"), name);
                Vector2 at = _stage is null ? new Vector2(0, -UsualRadius) : _stage.GetOffset(ChosenRole);
                WriteAt(mark, at);
                WriteDegrees(mark, float.RadiansToDegrees(MathF.Atan2(at.X, -at.Y)));
                JsonObject ring = (JsonObject)version["ring"]!;
                RemoveText(ring["roles"] as JsonArray, name);
                if (((JsonArray)ring["roles"]!).Count == 0)
                {
                    version.Remove("ring");
                }
            }

            Hold();
        }
    }

    public bool HasRing
    {
        get { return Version?["ring"] is JsonObject; }
    }

    /// <summary>In centimetres.</summary>
    public double RingRadius
    {
        get
        {
            JsonObject? ring = Version?["ring"] as JsonObject;
            return ring is null ? 0 : Math.Round(ReadNumber(ring, "radius", UsualRadius) * Centimetres, 1);
        }
        set
        {
            if (HasRing)
            {
                WriteRadius((float)value / Centimetres);
                Hold();
            }
        }
    }

    internal JsonNode? ReadWhen(string role)
    {
        JsonObject? when = Version?["when"] as JsonObject;
        return when?[role];
    }

    /// <summary>Keeps the conditions as the file writes them, and nothing for none.</summary>
    internal void WriteWhen(string role, JsonNode? conditions)
    {
        JsonObject? version = Version;
        if (version is null)
        {
            return;
        }

        JsonObject when = Inside(version, "when");
        JsonArray? list = conditions as JsonArray;
        if (conditions is null || (list is not null && list.Count == 0))
        {
            when.Remove(role);
        }
        else
        {
            when[role] = conditions;
        }

        if (when.Count == 0)
        {
            version.Remove("when");
        }

        Hold();
    }

    internal JsonNode ReadNeeds()
    {
        JsonNode? needs = Version?[ActNeedsRoot.Key];
        return needs is null ? new JsonArray() : needs.DeepClone();
    }

    internal void WriteNeeds(JsonArray? needs)
    {
        JsonObject? version = Version;
        if (version is null)
        {
            return;
        }

        if (needs is null || needs.Count == 0)
        {
            version.Remove(ActNeedsRoot.Key);
        }
        else
        {
            version[ActNeedsRoot.Key] = needs.DeepClone();
        }

        Hold();
    }

    private bool IsOnRing(string name)
    {
        JsonArray? roles = (Version?["ring"] as JsonObject)?["roles"] as JsonArray;
        for (int i = 0; roles is not null && i < roles.Count; i++)
        {
            if (roles[i] is not null && roles[i]!.ToString() == name)
            {
                return true;
            }
        }

        return false;
    }

    private void WriteRadius(float radius)
    {
        double rounded = Math.Round(Math.Max(MathF.Round(radius / RadiusStep) * RadiusStep, LeastRadius), 2);
        JsonObject ring = Inside(Version!, "ring");
        WriteNumber(ring, "radius", rounded, UsualRadius);
    }

    // Lists of rules for another version or role are made anew; else each shows what the file has now.
    private void ReadRules()
    {
        string[] names = new string[Roles.Count];
        for (int i = 0; i < names.Length; i++)
        {
            names[i] = Roles[i].Name;
        }

        string all = string.Join("\n", names);
        if (all != string.Join("\n", RoleNames))
        {
            RoleNames = names;
        }

        if (Array.IndexOf(names, _asked) < 0)
        {
            _asked = names.Length == 0 ? string.Empty : names[0];
        }

        RuleTypes? rules = _types.Rules;
        if (rules is null || _file is null || names.Length == 0)
        {
            return;
        }

        string of = _version + "\n" + _asked + "\n" + all;
        if (of == _rulesOf)
        {
            When!.Refresh();
            Needs!.Refresh();
            return;
        }

        _rulesOf = of;
        JsonSerializerOptions options = rules.CreateJsonOptions();
        options.TypeInfoResolver = new DefaultJsonTypeInfoResolver();
        ActWhenValue when = new ActWhenValue(this, _asked, options);
        When = (JsonListFieldViewModel)RuleValueRoot.CreateField(when, options, _files)!;
        When.Refresh();
        ActNeedsRoot root = new ActNeedsRoot(this, _library.ReadNeedForms(_file), rules);
        JsonFieldValue needs = new JsonFieldValue(root, "Needs", new string[] { ActNeedsRoot.Key }, new JsonArray());
        Needs = new JsonListFieldViewModel(needs, _files);
        Needs.Refresh();
    }
}
