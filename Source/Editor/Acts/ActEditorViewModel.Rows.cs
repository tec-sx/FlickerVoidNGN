using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Acts;
using Straylight.Extensions.Acts.Files;

namespace Straylight.Editor.Acts;

/// <summary>The rows of the panel: what the act is, and the role, the mark or the point chosen, each read from the file and written back alone.</summary>
public sealed partial class ActEditorViewModel
{
    private const float Centimetres = 100;
    private const string NoLimb = "Nothing";
    private const string OnSpot = "The spot";
    private const string Between = "Between them";

    private bool _showsLacks = true;

    private static readonly string[] SourceWords = new string[] { "instigator", "target", "given", "found" };
    private static readonly string[] LeaveWords = new string[] { "stop", "carryOn", "close" };

    public IReadOnlyList<string> Sources { get; } = new string[] { "Whoever begins it", "Whom it is asked of", "Whoever is brought", "Whoever is near" };

    public IReadOnlyList<string> Leaves { get; } = new string[] { "It ends", "The others go on", "The others close up" };

    public string ChosenName
    {
        get { return Part is null ? string.Empty : Part.Name; }
        set
        {
            string name = value.Trim();
            if (Part is null || name.Length == 0 || name == Part.Name || name == ActFile.SpotName || IsTaken(name))
            {
                OnPropertyChanged(nameof(ChosenName));
                return;
            }

            string old = Part.Name;
            if (IsMeetChosen)
            {
                RenameMeet(old, name);
                Hold();
                Choose(MeetStart + name);
                return;
            }

            ActRoleRow row = ChosenRow!;
            RenameRole(old, name);
            Hold();
            // Whoever stood in for it still does.
            ActRoleRow? renamed = null;
            for (int i = 0; i < Roles.Count; i++)
            {
                if (Roles[i].Name == name)
                {
                    renamed = Roles[i];
                }
            }

            if (renamed is not null)
            {
                renamed.StandInIndex = row.StandInIndex;
                renamed.Size = row.Size;
                renamed.GhostSize = row.GhostSize;
                renamed.HasGhost = row.HasGhost;
            }

            Choose(RoleStart + name);
        }
    }

    public string ChosenIcon
    {
        get { return Part is null ? nameof(LucideIcons.Person) : Part.Icon; }
    }

    public bool HasChosen
    {
        get { return Part is not null; }
    }

    /// <summary>Whether the role chosen may come otherwise, or not at all: any but the one who leads.</summary>
    public bool IsLedChosen
    {
        get { return ChosenRole > 0; }
    }

    public int SourceIndex
    {
        get
        {
            JsonObject? role = ChosenFields;
            if (role is null)
            {
                return 0;
            }

            int usual = ChosenRow!.IsThing ? 2 : Math.Min(ChosenRole, 3);
            int word = Array.IndexOf(SourceWords, ReadText(role, "from", SourceWords[usual]));
            return Math.Max(word, 0);
        }
        set
        {
            JsonObject? role = ChosenFields;
            if (role is null || value < 0 || value == SourceIndex)
            {
                return;
            }

            role["from"] = SourceWords[value];
            Hold();
        }
    }

    /// <summary>The tag whoever takes the role has to carry; none takes anybody.</summary>
    public string Accepts
    {
        get
        {
            JsonObject? role = ChosenFields;
            return role is null ? string.Empty : ReadText(role, "accepts", string.Empty);
        }
        set
        {
            JsonObject? role = ChosenFields;
            if (role is null || value is null || value == Accepts)
            {
                return;
            }

            WriteText(role, "accepts", value.Trim(), string.Empty);
            Hold();
        }
    }

    public bool IsOptional
    {
        get { return ChosenFields is not null && ReadSwitch(ChosenFields, "optional"); }
        set
        {
            if (ChosenFields is not null && value != IsOptional)
            {
                WriteSwitch(ChosenFields, "optional", value);
                Hold();
            }
        }
    }

    public int LeaveIndex
    {
        get { return ChosenFields is null ? 0 : Math.Max(Array.IndexOf(LeaveWords, ReadText(ChosenFields, "leave", LeaveWords[0])), 0); }
        set
        {
            if (ChosenFields is not null && value >= 0 && value != LeaveIndex)
            {
                WriteText(ChosenFields, "leave", LeaveWords[value], LeaveWords[0]);
                Hold();
            }
        }
    }

    /// <summary>Whether the version says where the role chosen stands.</summary>
    public bool HasMark
    {
        get { return IsRoleChosen && ChosenPlace is not null && !OnRing; }
    }

    /// <summary>Whether the mark or the point chosen has a place of its own: not where one stays, nor in the ring.</summary>
    public bool HasPlace
    {
        get { return (IsMeetChosen || HasMark) && !Stays; }
    }

    /// <summary>The place of the mark or the point chosen to the right of the spot, in centimetres.</summary>
    public double PlaceRight
    {
        get { return ChosenPlace is null ? 0 : Math.Round(ReadAt(ChosenPlace).X * Centimetres, 1); }
        set
        {
            if (ChosenPlace is not null)
            {
                Vector2 at = ReadAt(ChosenPlace);
                at.X = (float)value / Centimetres;
                WriteAt(ChosenPlace, at);
                Hold();
            }
        }
    }

    public double PlaceAhead
    {
        get { return ChosenPlace is null ? 0 : Math.Round(ReadAt(ChosenPlace).Y * Centimetres, 1); }
        set
        {
            if (ChosenPlace is not null)
            {
                Vector2 at = ReadAt(ChosenPlace);
                at.Y = (float)value / Centimetres;
                WriteAt(ChosenPlace, at);
                Hold();
            }
        }
    }

    /// <summary>Over the ground, or over the joint a point is measured by, in centimetres.</summary>
    public double PlaceHeight
    {
        get { return ChosenPlace is null ? 0 : Math.Round(ReadNumber(ChosenPlace, "height", 0) * Centimetres, 1); }
        set
        {
            if (ChosenPlace is not null)
            {
                WriteNumber(ChosenPlace, "height", value / Centimetres, 0);
                Hold();
            }
        }
    }

    public bool HasHeight
    {
        get { return IsMeetChosen || (HasMark && !IsPersonChosen); }
    }

    public double Facing
    {
        get { return ChosenPlace is null ? 0 : ReadNumber(ChosenPlace, "facing", 0); }
        set
        {
            if (ChosenPlace is not null)
            {
                WriteDegrees(ChosenPlace, value);
                Hold();
            }
        }
    }

    /// <summary>Whether they stay where they are, as one who sits.</summary>
    public bool Stays
    {
        get { return ChosenPlace is not null && ReadSwitch(ChosenPlace, "stays"); }
        set
        {
            if (ChosenPlace is not null && value != Stays)
            {
                WriteSwitch(ChosenPlace, "stays", value);
                Hold();
            }
        }
    }

    /// <summary>The points a mark may be moved nearer to or further from, so a hand reaches it.</summary>
    public IReadOnlyList<string> Fits
    {
        get
        {
            List<string> fits = new List<string>();
            fits.Add(NoLimb);
            JsonObject? meets = Version?["meets"] as JsonObject;
            if (meets is not null)
            {
                foreach (KeyValuePair<string, JsonNode?> meet in meets)
                {
                    fits.Add(meet.Key);
                }
            }

            return fits;
        }
    }

    public string? Fit
    {
        get
        {
            JsonObject? fit = ChosenPlace?["fit"] as JsonObject;
            return fit is null ? NoLimb : ReadText(fit, "meet", NoLimb);
        }
        set
        {
            if (_isShowing || value is null || ChosenPlace is null || value == Fit)
            {
                return;
            }

            if (value == NoLimb)
            {
                ChosenPlace.Remove("fit");
            }
            else
            {
                JsonObject fit = Inside(ChosenPlace, "fit");
                fit["meet"] = value;
                if (!fit.ContainsKey("limb"))
                {
                    fit["limb"] = "Arm.Right";
                }
            }

            Hold();
        }
    }

    /// <summary>What a point is of: the spot, or a thing it goes with.</summary>
    public IReadOnlyList<string> Holders
    {
        get
        {
            List<string> holders = new List<string>();
            holders.Add(OnSpot);
            for (int i = 0; i < Roles.Count; i++)
            {
                if (Roles[i].IsThing)
                {
                    holders.Add(Roles[i].Name);
                }
            }

            return holders;
        }
    }

    public string? Holder
    {
        get { return ChosenPlace is null ? OnSpot : ReadText(ChosenPlace, "on", OnSpot); }
        set
        {
            if (!_isShowing && value is not null && IsMeetChosen && value != Holder)
            {
                WriteText(ChosenPlace!, "on", value, OnSpot);
                Hold();
            }
        }
    }

    /// <summary>The joint whose height a point takes, so it suits whoever stands there; none is a height over the ground.</summary>
    public string Joint
    {
        get { return ChosenPlace is null ? string.Empty : ReadText(ChosenPlace, "joint", string.Empty); }
        set
        {
            if (value is not null && IsMeetChosen && value.Trim() != Joint)
            {
                WriteText(ChosenPlace!, "joint", value.Trim(), string.Empty);
                Hold();
            }
        }
    }

    public string Tag
    {
        get { return ReadText(Fields, "tag", string.Empty); }
        set
        {
            if (value is not null && value.Trim() != Tag)
            {
                WriteText(Fields, "tag", value.Trim(), string.Empty);
                Hold();
            }
        }
    }

    /// <summary>How long the first waits for the last, in seconds; 0 waits as long as it takes.</summary>
    public double Patience
    {
        get { return ReadNumber(Fields, "patience", 0); }
        set
        {
            WriteNumber(Fields, "patience", value, 0);
            Hold();
        }
    }

    /// <summary>Where it is done: between those who take part, or where one of them or a thing is.</summary>
    public IReadOnlyList<string> SpotChoices
    {
        get
        {
            List<string> choices = new List<string>();
            choices.Add(Between);
            for (int i = 0; i < Roles.Count; i++)
            {
                choices.Add(Roles[i].Name);
            }

            return choices;
        }
    }

    public string? SpotAt
    {
        get
        {
            JsonObject? spot = Fields["spot"] as JsonObject;
            string at = spot is null ? string.Empty : ReadText(spot, "at", string.Empty);
            return at.Length == 0 || at == "between" ? Between : at;
        }
        set
        {
            if (!_isShowing && value is not null && value != SpotAt)
            {
                JsonObject spot = Inside(Fields, "spot");
                WriteText(spot, "at", value, Between);
                Hold();
            }
        }
    }

    /// <summary>How far the spot may turn to show them better, in degrees.</summary>
    public double TurnToPicture
    {
        get
        {
            JsonObject? spot = Fields["spot"] as JsonObject;
            return spot is null ? 0 : ReadNumber(spot, "turnToPicture", 0);
        }
        set
        {
            JsonObject spot = Inside(Fields, "spot");
            WriteNumber(spot, "turnToPicture", value, 0);
            Hold();
        }
    }

    /// <summary>Whether a quarter turn of the spot is tried where it doesn't fit.</summary>
    public bool Turns
    {
        get
        {
            JsonObject? spot = Fields["spot"] as JsonObject;
            return spot is not null && ReadSwitch(spot, "turns");
        }
        set
        {
            if (value != Turns)
            {
                JsonObject spot = Inside(Fields, "spot");
                WriteSwitch(spot, "turns", value);
                Hold();
            }
        }
    }

    /// <summary>The first versions' reasons not to play, a line each, for the bar over the stage.</summary>
    public string Lacks
    {
        get
        {
            string lacks = string.Empty;
            for (int i = 0; i < Versions.Count; i++)
            {
                if (Versions[i].IsLacking)
                {
                    lacks += Versions[i].Lack + "\n";
                }
            }

            return lacks.TrimEnd();
        }
    }

    public bool HasLacks
    {
        get { return _showsLacks && Lacks.Length > 0; }
    }

    /// <summary>Whether the reasons are listed over the stage; they are until they are put away.</summary>
    public bool ShowsLacks
    {
        get { return _showsLacks; }
        set
        {
            _showsLacks = value;
            OnPropertyChanged(nameof(ShowsLacks));
            OnPropertyChanged(nameof(HasLacks));
        }
    }

    private JsonObject? ChosenFields
    {
        get { return IsRoleChosen ? FindRole(Part!.Name) : null; }
    }

    // The mark of the role chosen in the version shown, or the point chosen.
    private JsonObject? ChosenPlace
    {
        get
        {
            if (Part is null)
            {
                return null;
            }

            JsonObject? places = Version?[IsMeetChosen ? "meets" : "marks"] as JsonObject;
            return places?[Part.Name] as JsonObject;
        }
    }

    private void TellLacks()
    {
        OnPropertyChanged(nameof(Lacks));
        OnPropertyChanged(nameof(HasLacks));
    }

    private bool IsTaken(string name)
    {
        for (int i = 0; i < Parts.Count; i++)
        {
            if (Parts[i].Name == name)
            {
                return true;
            }
        }

        return false;
    }
}
