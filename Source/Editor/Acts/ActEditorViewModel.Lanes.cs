using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Acts;
using Straylight.Editor.Core.Setups.Timelines;
using Straylight.Editor.Core.Timelines;
using Straylight.Extensions.Acts;
using Straylight.Extensions.Acts.Files;
using Straylight.Framework.Animation.Graphs;
using Straylight.Framework.Animation.Timelines;

using TimelineLane = Straylight.Framework.Animation.Timelines.TimelineLane;

namespace Straylight.Editor.Acts;

/// <summary>
/// The lanes of the version shown: its enter, hold and leave one after the other on one ruler, a band each. A clip is of the part in
/// whose band it begins, and each part is kept in the file with its times from its own start.
/// </summary>
public sealed partial class ActEditorViewModel
{
    /// <summary>How long the band of a part with nothing in it is, so something can be put there.</summary>
    private const double EmptyLength = 1;

    // Times as short in the file as they were set.
    private const int Decimals = 4;

    private const string PartTint = "EditorCue4";
    private const string UntilEnd = "Its end";
    private const string NeverCut = "Never";

    private static readonly string[] PartNames = new string[] { "Enter", "Hold", "Leave" };
    private static readonly string[] PartFields = new string[] { "enter", "hold", "leave" };

    private readonly PoseGraphFile _parts = new PoseGraphFile();

    /// <summary>Where each part begins on the ruler, and where the last ends.</summary>
    private readonly double[] _starts = new double[PartFields.Length + 1];
    private readonly bool[] _isKept = new bool[PartFields.Length];
    private readonly Dictionary<object, ActLaneItem> _items = new Dictionary<object, ActLaneItem>(ReferenceEqualityComparer.Instance);
    private string _partsText = string.Empty;
    private int _partShown = -1;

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

    /// <summary>Until when the act can be cut while it begins: an event of its first part, its end or never.</summary>
    public IReadOnlyList<string> CutChoices
    {
        get
        {
            List<string> choices = new List<string>();
            choices.Add(UntilEnd);
            TimelineFile? all = _lanes?.File;
            for (int i = 0; all is not null && i < all.Lanes.Count; i++)
            {
                for (int j = 0; j < all.Lanes[i].Events.Count; j++)
                {
                    TimelineEvent moment = all.Lanes[i].Events[j];
                    if (GetPart(moment, moment.Time) == 0 && !choices.Contains(moment.Name))
                    {
                        choices.Add(moment.Name);
                    }
                }
            }

            choices.Add(NeverCut);
            return choices;
        }
    }

    public string? CutUntil
    {
        get
        {
            JsonObject? enter = Version?[PartFields[0]] as JsonObject;
            if (enter is null)
            {
                return UntilEnd;
            }

            return enter.ContainsKey("canBeCut") && !ReadSwitch(enter, "canBeCut") ? NeverCut : ReadText(enter, "cutUntil", UntilEnd);
        }
        set
        {
            JsonObject? enter = Version?[PartFields[0]] as JsonObject;
            if (_isShowing || value is null || enter is null || value == CutUntil)
            {
                return;
            }

            enter.Remove("canBeCut");
            enter.Remove("cutUntil");
            if (value == NeverCut)
            {
                enter["canBeCut"] = false;
            }
            else if (value != UntilEnd)
            {
                enter["cutUntil"] = value;
            }

            Hold();
        }
    }

    public ActStateType FindPart(double time, out float from)
    {
        int part = FindPart(time);
        from = (float)(time - _starts[part]);
        return ActStateType.Enter + part;
    }

    /// <summary>Shows the lanes of the role of the number alone, or all again.</summary>
    public void ShowAlone(int role)
    {
        if (role < Roles.Count)
        {
            Lanes.ToggleAlone(Roles[role].Name);
        }
    }

    // The last part that has begun by then.
    private int FindPart(double time)
    {
        int found = 0;
        for (int i = 1; i < PartFields.Length; i++)
        {
            if (HasPart(i) && time >= _starts[i] - (0.5 / SetupTimelinesViewModel.FramesPerSecond))
            {
                found = i;
            }
        }

        return found;
    }

    private int GetPart(object item, float time)
    {
        ActLaneItem known;
        return _items.TryGetValue(item, out known) && known.Time == time ? known.Part : FindPart(time);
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
        _items.Clear();
        TimelineFile all = new TimelineFile();
        JsonObject? version = Version;
        for (int i = 0; i < PartFields.Length; i++)
        {
            _isKept[i] = false;
            double length = 0;
            JsonNode? data = version?[PartFields[i]];
            if (data is not null)
            {
                length = EmptyLength;
                TimelineFile? part = ReadPart(i, data);
                if (part is not null)
                {
                    length = MeasurePart(part);
                    AddPart(all, part, i);
                }
            }

            _starts[i + 1] = _starts[i] + length;
        }

        Bind(all);
        _parts.Timelines.Clear();
        _parts.Timelines[Name] = all;
        if (_lanes is null)
        {
            return;
        }

        double time = _lanes.Time;
        ShowTints();
        _lanes.Reload();
        _lanes.Time = Math.Min(time, _starts[PartFields.Length]);
        ShowBands();
    }

    private TimelineFile? ReadPart(int part, JsonNode data)
    {
        try
        {
            byte[] bytes = Encoding.UTF8.GetBytes(data.ToJsonString());
            return _types.Read<TimelineFile>(Path, bytes);
        }
        catch (Exception exception) when (exception is InvalidDataException || exception is JsonException || exception is InvalidOperationException)
        {
            _isKept[part] = true;
            _kept.Add(PartNames[part] + " is kept as it is and has no lanes here: " + exception.Message);
            return null;
        }
    }

    private static double MeasurePart(TimelineFile part)
    {
        double length = TimelineLabels.Measure(part);
        return length > 0 ? length : EmptyLength;
    }

    // Lays the clips and events of a part on the lanes of the whole, from its start; the first lane of a kind goes on the first.
    private void AddPart(TimelineFile all, TimelineFile part, int number)
    {
        List<TimelineLane> taken = new List<TimelineLane>();
        for (int i = 0; i < part.Lanes.Count; i++)
        {
            TimelineLane lane = part.Lanes[i];
            Move(lane, _starts[number]);
            Remember(lane, number);
            TimelineLane? same = null;
            for (int j = 0; j < all.Lanes.Count && same is null; j++)
            {
                TimelineLane other = all.Lanes[j];
                if (other.Binding == lane.Binding && other.Kind == lane.Kind && other.Scope == lane.Scope && !taken.Contains(other))
                {
                    same = other;
                }
            }

            if (same is null)
            {
                all.Lanes.Add(lane);
                taken.Add(lane);
                continue;
            }

            same.Clips.AddRange(lane.Clips);
            same.Events.AddRange(lane.Events);
            taken.Add(same);
        }
    }

    private static void Move(TimelineLane lane, double by)
    {
        for (int i = 0; i < lane.Clips.Count; i++)
        {
            lane.Clips[i].Start = (float)Math.Round(lane.Clips[i].Start + by, Decimals);
        }

        for (int i = 0; i < lane.Events.Count; i++)
        {
            lane.Events[i].Time = (float)Math.Round(lane.Events[i].Time + by, Decimals);
        }
    }

    private void Remember(TimelineLane lane, int part)
    {
        for (int i = 0; i < lane.Clips.Count; i++)
        {
            _items[lane.Clips[i]] = new ActLaneItem(part, lane.Clips[i].Start);
        }

        for (int i = 0; i < lane.Events.Count; i++)
        {
            _items[lane.Events[i]] = new ActLaneItem(part, lane.Events[i].Time);
        }
    }

    // The roles, the things and the spot are what the lanes play on; the file says none of it, and nothing of a part's end.
    private void Bind(TimelineFile part)
    {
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

    // A band for each part, the one at the time shown lit, and the stretch that can still be cut shaded.
    private void ShowBands()
    {
        TimelineViewModel timeline = Lanes.Timeline;
        timeline.Regions.Clear();
        _partShown = FindPart(Lanes.Time);
        for (int i = 0; i < PartFields.Length; i++)
        {
            if (!HasPart(i))
            {
                continue;
            }

            TimelineRegion region = new TimelineRegion();
            region.Name = PartNames[i];
            region.Start = _starts[i];
            region.Length = _starts[i + 1] - _starts[i];
            region.Tint = PartTint;
            region.State = i == _partShown ? RegionState.Live : RegionState.Idle;
            region.Note = i == 1 ? "goes round" : null;
            timeline.Regions.Add(region);
        }

        timeline.ShadedUntil = FindCut();
        Lanes.SetRound(_starts[1], HasPart(1) ? _starts[2] : _starts[1]);
        timeline.Invalidate();
        ShowCut();
    }

    private void ShowCut()
    {
        bool wasShowing = _isShowing;
        _isShowing = true;
        OnPropertyChanged(nameof(CutChoices));
        OnPropertyChanged(nameof(CutUntil));
        _isShowing = wasShowing;
    }

    private double FindCut()
    {
        string? until = CutUntil;
        if (until == NeverCut)
        {
            return 0;
        }

        TimelineFile? all = Lanes.File;
        for (int i = 0; all is not null && i < all.Lanes.Count; i++)
        {
            for (int j = 0; j < all.Lanes[i].Events.Count; j++)
            {
                if (all.Lanes[i].Events[j].Name == until)
                {
                    return all.Lanes[i].Events[j].Time;
                }
            }
        }

        return _starts[1];
    }

    private void HandleLanesChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SetupTimelinesViewModel.Time) && FindPart(Lanes.Time) != _partShown)
        {
            ShowBands();
        }
    }

    // A band pressed on the ruler is gone to.
    private void HandleBandChosen()
    {
        TimelineRegion? region = Lanes.Timeline.SelectedRegion;
        if (region is not null)
        {
            Lanes.Time = region.Start;
        }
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

    // Told after each edit of the lanes: every part is written back where it was, and those after one that grew or shrank move along.
    private void KeepParts()
    {
        JsonObject? version = Version;
        TimelineFile? all = Lanes.File;
        if (version is null || all is null)
        {
            return;
        }

        double[] starts = new double[_starts.Length];
        int shown = FindPart(Lanes.Time);
        for (int part = 0; part < PartFields.Length; part++)
        {
            double length = 0;
            if (HasPart(part) || part == 0)
            {
                TimelineFile written = TakePart(all, part, part == shown);
                length = MeasurePart(written);
                WritePart(version, part, written);
            }

            starts[part + 1] = starts[part] + length;
        }

        double time = Lanes.Time + starts[shown] - _starts[shown];
        MoveClips(all, starts);
        starts.CopyTo(_starts, 0);
        _partsText = WritePartsText();
        Hold();
        Lanes.MarkSaved();
        Lanes.ShowMoved();
        Lanes.Time = time;
        ShowBands();
    }

    // What of the lanes begins in the part's band, from its start; a lane with nothing on it yet is of the part shown.
    private TimelineFile TakePart(TimelineFile all, int part, bool isShown)
    {
        TimelineFile copy = _types.Copy(all);
        copy.Bindings.Clear();
        for (int i = copy.Lanes.Count - 1; i >= 0; i--)
        {
            TimelineLane lane = copy.Lanes[i];
            bool isEmpty = lane.Clips.Count + lane.Events.Count == 0;
            for (int j = lane.Clips.Count - 1; j >= 0; j--)
            {
                if (GetPart(all.Lanes[i].Clips[j], lane.Clips[j].Start) != part)
                {
                    lane.Clips.RemoveAt(j);
                }
            }

            for (int j = lane.Events.Count - 1; j >= 0; j--)
            {
                if (GetPart(all.Lanes[i].Events[j], lane.Events[j].Time) != part)
                {
                    lane.Events.RemoveAt(j);
                }
            }

            bool isOut = isEmpty ? !isShown : lane.Clips.Count + lane.Events.Count == 0;
            if (isOut)
            {
                copy.Lanes.RemoveAt(i);
                continue;
            }

            Move(lane, -_starts[part]);
        }

        return copy;
    }

    // Only the lanes are shown here, so what else the part says stays.
    private void WritePart(JsonObject version, int part, TimelineFile lanes)
    {
        if (_isKept[part])
        {
            return;
        }

        byte[] bytes = _types.Write(lanes);
        JsonObject written = (JsonObject)JsonNode.Parse(bytes)!;
        JsonNode? list = written["lanes"];
        JsonObject fields = Inside(version, PartFields[part]);
        fields["lanes"] = list is null ? new JsonArray() : list.DeepClone();
    }

    private void MoveClips(TimelineFile all, double[] starts)
    {
        for (int i = 0; i < all.Lanes.Count; i++)
        {
            TimelineLane lane = all.Lanes[i];
            for (int j = 0; j < lane.Clips.Count; j++)
            {
                TimelineClip clip = lane.Clips[j];
                int part = GetPart(clip, clip.Start);
                clip.Start = (float)Math.Round(clip.Start + starts[part] - _starts[part], Decimals);
                _items[clip] = new ActLaneItem(part, clip.Start);
            }

            for (int j = 0; j < lane.Events.Count; j++)
            {
                TimelineEvent moment = lane.Events[j];
                int part = GetPart(moment, moment.Time);
                moment.Time = (float)Math.Round(moment.Time + starts[part] - _starts[part], Decimals);
                _items[moment] = new ActLaneItem(part, moment.Time);
            }
        }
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
