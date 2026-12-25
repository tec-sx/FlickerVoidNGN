using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text.Json.Nodes;

namespace Straylight.Editor.Acts;

/// <summary>The marks and the points of the version shown, listed as its file has them.</summary>
public sealed partial class ActEditorViewModel
{
    private const string NoValue = "-";

    public IReadOnlyList<ActMarkRow> Marks
    {
        get
        {
            JsonObject? marks = Version?["marks"] as JsonObject;
            ActMarkRow[] rows = new ActMarkRow[Roles.Count];
            for (int i = 0; i < rows.Length; i++)
            {
                rows[i] = MakeMark(Roles[i], marks?[Roles[i].Name] as JsonObject);
            }

            return rows;
        }
    }

    public IReadOnlyList<ActMeetRow> Meets
    {
        get
        {
            List<ActMeetRow> rows = new List<ActMeetRow>();
            JsonObject? meets = Version?["meets"] as JsonObject;
            if (meets is null)
            {
                return rows;
            }

            foreach (KeyValuePair<string, JsonNode?> item in meets)
            {
                JsonObject? meet = item.Value as JsonObject;
                if (meet is not null)
                {
                    bool isChosen = IsMeetChosen && Part!.Name == item.Key;
                    rows.Add(new ActMeetRow(this, item.Key, DescribeMeet(meet), isChosen));
                }
            }

            return rows;
        }
    }

    public bool HasMeets
    {
        get { return Version?["meets"] is JsonObject; }
    }

    internal void ChooseMeet(string name)
    {
        Choose(MeetStart + name);
    }

    private ActMarkRow MakeMark(ActRoleRow role, JsonObject? mark)
    {
        string right = NoValue;
        string ahead = NoValue;
        string facing = NoValue;
        string fit = NoValue;
        if (IsOnRing(role.Name))
        {
            right = "ring";
        }
        else if (mark is not null && ReadSwitch(mark, "stays"))
        {
            right = "stays";
        }
        else if (mark is not null)
        {
            Vector2 at = ReadAt(mark);
            right = WriteMetres(at.X);
            ahead = WriteMetres(at.Y);
            facing = ReadNumber(mark, "facing", 0).ToString("0.#", CultureInfo.InvariantCulture) + "°";
            JsonObject? fitted = mark["fit"] as JsonObject;
            fit = fitted is null ? NoValue : ReadText(fitted, "limb", NoValue);
        }

        return new ActMarkRow(role.Name, role.Brush, right, ahead, facing, fit, role.IsChosen, role.ChooseCommand);
    }

    // As 0, 0.42 m · height of Other's spine_03.
    private static string DescribeMeet(JsonObject meet)
    {
        Vector2 at = ReadAt(meet);
        double height = ReadNumber(meet, "height", 0);
        string joint = ReadText(meet, "joint", string.Empty);
        string on = ReadText(meet, "on", string.Empty);
        string text = at.X.ToString("0.##", CultureInfo.InvariantCulture) + ", " + WriteMetres(at.Y);
        if (joint.Length > 0)
        {
            JsonArray? of = meet["of"] as JsonArray;
            string whose = of is null ? string.Empty : string.Join(", ", of) + "'s ";
            text += " · height of " + whose + joint;
        }

        if (joint.Length == 0)
        {
            text += " · " + WriteMetres((float)height) + " high";
        }
        else if (height != 0)
        {
            text += (height > 0 ? " +" : " ") + WriteMetres((float)height);
        }

        return on.Length == 0 ? text : on + " · " + text;
    }

    private static string WriteMetres(float metres)
    {
        return Math.Round(metres, 2).ToString("0.##", CultureInfo.InvariantCulture) + " m";
    }
}
