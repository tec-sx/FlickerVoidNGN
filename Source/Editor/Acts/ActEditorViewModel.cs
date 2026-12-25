using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;

using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Assets;
using Straylight.Editor.Core.Acts;
using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Setups.Files;
using Straylight.Editor.Core.Setups.Timelines;
using Straylight.Editor.Creations;
using Straylight.Extensions.Acts.Files;

namespace Straylight.Editor.Acts;

/// <summary>
/// The panel of an act: who takes part and who stands in for them, the version shown with its marks and the points where hands meet, and
/// the lanes of its parts. The file's fields are changed one by one, so what this panel doesn't know stays as it was.
/// </summary>
public sealed partial class ActEditorViewModel : CreationViewModel, IActEditing
{
    /// <summary>The shortest and the tallest a role is tried with.</summary>
    public const float Smallest = 0.85f;
    public const float Tallest = 1.15f;

    /// <summary>What is picked from a list that changes with what is shown.</summary>
    private static readonly string[] Picked = new string[] { nameof(Fit), nameof(Holder), nameof(SpotAt), nameof(CutUntil), nameof(Asked), nameof(VersionIndex) };

    private readonly ActLibrary _library;
    private readonly SetupTypes _types;
    private readonly FindContentFiles _files;
    private readonly List<ActStandIn> _people;
    private readonly List<ActStandIn> _things;
    private readonly List<string> _problems = new List<string>();
    private readonly List<string> _kept = new List<string>();
    private ActFile? _file;
    private ActStage? _stage;
    private SetupTimelinesViewModel? _lanes;
    private bool _isShowing;
    private int _version;
    private int _shown = -1;
    private int _revision;

    public ActEditorViewModel(UnsavedContent content, EditorScene scene, ActLibrary library, SetupTypes types, FindContentFiles files, string path)
        : base(content, path, LucideIcons.People, "Act")
    {
        _library = library;
        _types = types;
        _files = files;
        _people = ActStandIns.FindPeople(scene);
        _things = ActStandIns.FindThings(scene);
        AddRoleCommand = new RelayCommand(AddRole);
        AddThingCommand = new RelayCommand(AddThing);
        AddMeetCommand = new RelayCommand(AddMeet);
        AddVersionCommand = new RelayCommand(AddVersion);
        RemoveVersionCommand = new RelayCommand(RemoveVersion);
        RemoveCommand = new RelayCommand(Remove);
        Read();
    }

    public ActFile? File
    {
        get { return _file; }
    }

    public int Shown
    {
        get { return _shown; }
    }

    public int Revision
    {
        get { return _revision; }
    }

    public SetupTimelinesViewModel Lanes
    {
        get { return _lanes!; }
    }

    public string Problems
    {
        get
        {
            string problems = string.Join("\n", _problems);
            string kept = string.Join("\n", _kept);
            return (problems + "\n" + kept).Trim();
        }
    }

    public bool HasProblems
    {
        get { return Problems.Length > 0; }
    }

    /// <summary>The stage they stand on, which plays what the lanes hold.</summary>
    public void Attach(ActStage stage)
    {
        _stage = stage;
        _lanes = new SetupTimelinesViewModel(Path, _parts, KeepParts, _types, _files, stage)
        {
            ChecksSetup = false,
        };
        _lanes.PropertyChanged += HandleLanesChanged;
        _lanes.Timeline.SelectionChanged += HandleBandChosen;
        ShowTints();
        ShowBands();
        _lanes.IsShown = true;
        OnPropertyChanged(nameof(Lanes));
    }

    public override void Dispose()
    {
        if (_lanes is not null)
        {
            _lanes.IsShown = false;
        }

        base.Dispose();
    }

    public ActStandIn? GetStandIn(int role)
    {
        ActRoleRow? row = FindRow(role);
        return row is null ? null : row.StandIn;
    }

    public float GetSize(int role)
    {
        ActRoleRow? row = FindRow(role);
        return row is null ? 1 : (float)row.Size;
    }

    public float GetGhost(int role)
    {
        ActRoleRow? row = FindRow(role);
        return row is null || !row.HasGhost ? 0 : (float)row.GhostSize;
    }

    /// <summary>Shows the ghost of whoever is chosen, else the last person's, or takes away those that show.</summary>
    public void ToggleGhost()
    {
        ActRoleRow? row = IsPersonChosen ? ChosenRow : null;
        bool isShown = false;
        for (int i = 0; i < Roles.Count; i++)
        {
            isShown |= Roles[i].HasGhost;
            if (!IsPersonChosen && !Roles[i].IsThing)
            {
                row = Roles[i];
            }
        }

        for (int i = 0; isShown && i < Roles.Count; i++)
        {
            Roles[i].HasGhost = false;
        }

        if (!isShown && row is not null)
        {
            row.HasGhost = true;
        }
    }

    public void ToggleLacks()
    {
        ShowsLacks = !ShowsLacks;
    }

    /// <summary>Others stand in, or as tall as they are shown now.</summary>
    public void ShowCast()
    {
        _revision++;
        _stage?.ShowCast();
    }

    public void MoveMark(int role, Vector2 at, float degrees)
    {
        string name = _file!.Roles[role].Name;
        if (IsOnRing(name))
        {
            WriteRadius(at.Length());
            Hold();
            return;
        }

        JsonObject mark = Inside(Inside(Version!, "marks"), name);
        WriteAt(mark, at);
        WriteDegrees(mark, degrees);
        Hold();
    }

    public void MoveMeet(int meet, Vector2 at)
    {
        string name = _file!.Versions[_shown].Meets[meet].Name;
        JsonObject point = Inside(Inside(Version!, "meets"), name);
        WriteAt(point, at);
        Hold();
    }

    public void ShowNextVersion()
    {
        if (Versions.Count > 0)
        {
            VersionIndex = (_version + 1) % Versions.Count;
        }
    }

    public void Tell(string[] lacks)
    {
        for (int i = 0; i < Versions.Count; i++)
        {
            int read = _file is null ? -1 : _file.FindVersion(Versions[i].Name);
            string lack = Versions[i].Name + ": it can't be read, so it never plays.";
            if (read >= 0)
            {
                lack = read < lacks.Length ? lacks[read] : string.Empty;
            }

            Versions[i].Lack = lack;
        }

        TellLacks();
    }

    protected override void Read()
    {
        _revision++;
        string text = Fields.ToJsonString();
        _problems.Clear();
        ListRoles();
        ListVersions();
        JsonObject? version = Version;
        using (JsonDocument document = JsonDocument.Parse(text))
        {
            // While the version shown can't be read, as with a condition whose tag is still to come, it is shown as it last could.
            ActFile? file = _library.Read(document.RootElement, Path, _problems);
            bool isWhole = file is not null && version is not null && file.FindVersion(NameOf(version, "Usual")) >= 0;
            if (file is not null && (isWhole || _file is null || _file.Roles.Length != file.Roles.Length))
            {
                _file = file;
            }
        }

        _shown = _file is null || version is null ? -1 : _file.FindVersion(NameOf(version, "Usual"));
        ListParts();
        ReadParts();
        ReadRules();
        // Those who stand in are the scene's: it is written anew when a role came or went.
        _stage?.ShowCast();
        ShowAll();
    }

    protected override void ShowPart()
    {
        for (int i = 0; i < Roles.Count; i++)
        {
            Roles[i].Show();
        }

        // A new lane goes to whoever is chosen, and the conditions shown are theirs.
        ActRoleRow? row = ChosenRow;
        if (row is not null && row.Name != _asked)
        {
            _asked = row.Name;
            ReadRules();
        }

        if (row is not null && _lanes is not null)
        {
            _lanes.PickBinding(row.Name);
        }

        ShowAll();
    }

    // A box whose list is another picks what it showed before in it, which is nobody's choice: what is written meanwhile is not taken,
    // and what is chosen is told once more after the lists.
    private void ShowAll()
    {
        if (_isShowing)
        {
            return;
        }

        _isShowing = true;
        OnPropertyChanged(string.Empty);
        for (int i = 0; i < Picked.Length; i++)
        {
            OnPropertyChanged(Picked[i]);
        }

        _isShowing = false;
    }

    // The object under the name, made when the file has none.
    private static JsonObject Inside(JsonObject fields, string name)
    {
        JsonObject? inside = fields[name] as JsonObject;
        if (inside is null)
        {
            inside = new JsonObject();
            fields[name] = inside;
        }

        return inside;
    }

    private static string NameOf(JsonObject fields, string otherwise)
    {
        return ReadText(fields, "name", otherwise);
    }

    private static string ReadText(JsonObject fields, string name, string otherwise)
    {
        JsonValue? value = fields[name] as JsonValue;
        string? text;
        if (value is not null && value.TryGetValue(out text) && text is not null)
        {
            return text;
        }

        return otherwise;
    }

    private static double ReadNumber(JsonObject fields, string name, double otherwise)
    {
        return ReadNumber(fields[name], otherwise);
    }

    // A number read from the file and one set here are kept as different types, so both are read as they are written.
    private static double ReadNumber(JsonNode? node, double otherwise)
    {
        JsonValue? value = node as JsonValue;
        double number;
        if (value is not null && value.GetValueKind() == JsonValueKind.Number
            && double.TryParse(value.ToJsonString(), NumberStyles.Float, CultureInfo.InvariantCulture, out number))
        {
            return number;
        }

        return otherwise;
    }

    private static bool ReadSwitch(JsonObject fields, string name)
    {
        JsonValue? value = fields[name] as JsonValue;
        bool isOn;
        return value is not null && value.TryGetValue(out isOn) && isOn;
    }

    // What is as it is without the field leaves it out.
    private static void WriteText(JsonObject fields, string name, string text, string usual)
    {
        if (text == usual)
        {
            fields.Remove(name);
            return;
        }

        fields[name] = text;
    }

    private static void WriteNumber(JsonObject fields, string name, double number, double usual)
    {
        if (number == usual)
        {
            fields.Remove(name);
            return;
        }

        fields[name] = Math.Round(number, 3);
    }

    private static void WriteSwitch(JsonObject fields, string name, bool isOn)
    {
        if (!isOn)
        {
            fields.Remove(name);
            return;
        }

        fields[name] = true;
    }

    private static Vector2 ReadAt(JsonObject fields)
    {
        JsonArray? at = fields["at"] as JsonArray;
        if (at is null || at.Count < 2)
        {
            return Vector2.Zero;
        }

        return new Vector2((float)ReadNumber(at[0], 0), (float)ReadNumber(at[1], 0));
    }

    private static void WriteAt(JsonObject fields, Vector2 at)
    {
        fields["at"] = new JsonArray(Math.Round(at.X, 3), Math.Round(at.Y, 3));
    }

    private static void WriteDegrees(JsonObject fields, double degrees)
    {
        double turned = Math.Round(Math.IEEERemainder(degrees, 360), 1);
        // Straight back is written as it is said.
        WriteNumber(fields, "facing", turned == -180 ? 180 : turned, 0);
    }

    // A name nothing of the taken has, with a number after it where it has to.
    private static string MakeName(string name, ICollection<string> taken)
    {
        string made = name;
        for (int number = 2; taken.Contains(made); number++)
        {
            made = name + " " + number;
        }

        return made;
    }

    private ActRoleRow? FindRow(int role)
    {
        if (_file is null || role < 0 || role >= _file.Roles.Length)
        {
            return null;
        }

        string name = _file.Roles[role].Name;
        for (int i = 0; i < Roles.Count; i++)
        {
            if (Roles[i].Name == name)
            {
                return Roles[i];
            }
        }

        return null;
    }
}
