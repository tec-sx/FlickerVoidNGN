using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Acts;
using Straylight.Extensions.Acts.Files;
using Straylight.Framework.Animation.Graphs;
using Straylight.Framework.Animation.Timelines;

namespace Straylight.Editor.Acts;

/// <summary>The lanes of the version shown: its enter, hold and leave as the timelines of a setup of their own, each kept in the file as it is edited.</summary>
public sealed partial class ActEditorViewModel
{
    private static readonly string[] PartNames = new string[] { "Enter", "Hold", "Leave" };
    private static readonly string[] PartFields = new string[] { "enter", "hold", "leave" };

    private readonly PoseGraphFile _parts = new PoseGraphFile();
    private string _partsText = string.Empty;

    public bool HasHold
    {
        get { return HasPart(1); }
        set { SwitchPart(1, value); }
    }

    public bool HasLeave
    {
        get { return HasPart(2); }
        set { SwitchPart(2, value); }
    }

    private bool HasPart(int part)
    {
        JsonObject? version = Version;
        return version is not null && version.ContainsKey(PartFields[part]);
    }

    // A part begins empty; one with lanes that is switched off comes back with an undo.
    private void SwitchPart(int part, bool isOn)
    {
        JsonObject? version = Version;
        if (version is null || HasPart(part) == isOn)
        {
            return;
        }

        if (isOn)
        {
            JsonObject empty = new JsonObject();
            empty["lanes"] = new JsonArray();
            version[PartFields[part]] = empty;
        }
        else
        {
            version.Remove(PartFields[part]);
        }

        Hold();
    }

    // Reads the parts of the version again when they are others than those shown, as after an undo or with another version.
    private void ReadParts()
    {
        string text = WritePartsText();
        if (text == _partsText)
        {
            return;
        }

        _partsText = text;
        _kept.Clear();
        _parts.Timelines.Clear();
        JsonObject? version = Version;
        for (int i = 0; version is not null && i < PartFields.Length; i++)
        {
            JsonNode? data = version[PartFields[i]];
            if (data is null)
            {
                continue;
            }

            try
            {
                byte[] bytes = Encoding.UTF8.GetBytes(data.ToJsonString());
                TimelineFile part = _types.Read<TimelineFile>(Path, bytes);
                Bind(part);
                _parts.Timelines[PartNames[i]] = part;
            }
            catch (Exception exception) when (exception is InvalidDataException || exception is JsonException || exception is InvalidOperationException)
            {
                _kept.Add(PartNames[i] + " is kept as it is and has no lanes here: " + exception.Message);
            }
        }

        if (_lanes is null)
        {
            return;
        }

        string chosen = _lanes.Chosen;
        double time = _lanes.Time;
        ShowTints();
        _lanes.Reload();
        OpenParts();
        if (_parts.Timelines.ContainsKey(chosen))
        {
            _lanes.Open(chosen);
            _lanes.Time = Math.Min(time, _lanes.Length);
        }
    }

    // The roles, the things and the spot are what the lanes play on; the file says none of it, and nothing of a part's end.
    private void Bind(TimelineFile part)
    {
        part.Bindings.Clear();
        for (int i = 0; i < Roles.Count; i++)
        {
            AddBinding(part, Roles[i].Name, i == 0);
        }

        AddBinding(part, ActFile.SpotName, false);
    }

    private static void AddBinding(TimelineFile part, string name, bool isLead)
    {
        TimelineBinding binding = new TimelineBinding();
        binding.Name = name;
        binding.Source = isLead ? TimelineBindingSource.Player : TimelineBindingSource.Named;
        part.Bindings.Add(binding);
    }

    private void OpenParts()
    {
        for (int i = 0; i < PartNames.Length; i++)
        {
            _lanes!.Open(PartNames[i]);
        }

        _lanes!.Open(PartNames[0]);
    }

    private void ShowTints()
    {
        Dictionary<string, string> tints = new Dictionary<string, string>(StringComparer.Ordinal);
        Dictionary<string, string> icons = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int i = 0; i < Roles.Count; i++)
        {
            tints[Roles[i].Name] = ActColors.GetKey(i);
            icons[Roles[i].Name] = Roles[i].IsThing ? nameof(LucideIcons.Prop) : nameof(LucideIcons.Person);
        }

        icons[ActFile.SpotName] = nameof(LucideIcons.Crosshair);
        _lanes!.Tints = tints;
        _lanes.Icons = icons;
    }

    // Told after each edit of the lanes: the part shown is written back where it was.
    private void KeepPart()
    {
        int part = Array.IndexOf(PartNames, Lanes.Chosen);
        JsonObject? version = Version;
        TimelineFile? file = Lanes.File;
        if (part < 0 || version is null || file is null)
        {
            return;
        }

        byte[] bytes = _types.Write(file);
        JsonObject written = (JsonObject)JsonNode.Parse(bytes)!;
        written.Remove("bindings");
        written.Remove("atEnd");
        version[PartFields[part]] = written;
        _partsText = WritePartsText();
        Hold();
        Lanes.MarkSaved();
    }

    private string WritePartsText()
    {
        StringBuilder text = new StringBuilder();
        for (int i = 0; i < Roles.Count; i++)
        {
            text.Append(Roles[i].Name).Append('\n');
        }

        JsonObject? version = Version;
        for (int i = 0; version is not null && i < PartFields.Length; i++)
        {
            JsonNode? data = version[PartFields[i]];
            text.Append(PartNames[i]);
            if (data is not null)
            {
                text.Append(data.ToJsonString());
            }
        }

        return text.ToString();
    }
}
